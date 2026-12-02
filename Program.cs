using Microsoft.AspNetCore.RateLimiting;
using IlumineEduca_backend.Infrastructure;
using Microsoft.Data.SqlClient;
using System.Globalization;
using System.Threading.RateLimiting;
using System.Security.Claims;
using Azure.Core;
using Azure.Identity;
using IlumineEduca_backend.Controllers;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// As mensagens internas do SQL podem conter valores de chaves e dados de conexão.
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None);

var origensFrontend = ProtecaoHttp.LerOrigens(builder.Configuration);
var configurarProxies = ProtecaoHttp.ConfigurarProxies(builder.Services, builder.Configuration);
var limiteLogin = ProtecaoHttp.LerLimite(builder.Configuration, "RateLimiting:LoginPermitLimit", 20);
var limiteCadastro = ProtecaoHttp.LerLimite(builder.Configuration, "RateLimiting:RegistrationPermitLimit", 10);
var acessoIa = new AcessoIa(builder.Configuration);
builder.Services.AddSingleton(acessoIa);

// Banco de dados
builder.Services.AddDbContext<IlumineEducaContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(origensFrontend)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders("Retry-After");
    });
});

// Services
builder.Services.AddScoped<ResponsavelService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CriancaService>();
builder.Services.AddScoped<AcessibilidadeService>();
builder.Services.AddScoped<AtividadeService>();
builder.Services.AddScoped<DadosUsoService>();
builder.Services.AddScoped<TermoDeUsoService>();
builder.Services.AddScoped<DisciplinaService>();
builder.Services.AddScoped<FaseService>();
builder.Services.AddScoped<ContextoEducacionalLumeService>();

// Chave secreta JWT
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "Chave JWT nao configurada."
    );

// Autenticacao JWT
builder.Services.AddAuthentication(
    JwtBearerDefaults.AuthenticationScheme
)
.AddJwtBearer(options =>
{
    options.MapInboundClaims = false;

    options.TokenValidationParameters =
        new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            ValidIssuer = "IlumineEduca",
            ValidAudience = "IlumineEducaFrontend",

            IssuerSigningKey = new SymmetricSecurityKey(
                Convert.FromBase64String(jwtKey)
            ),

            ValidAlgorithms = new[]
            {
                SecurityAlgorithms.HmacSha256
            },

            ClockSkew = TimeSpan.Zero
        };
});

builder.Services.AddAuthorization();
var mvc = builder.Services.AddControllers();
if (acessoIa.Habilitada)
{
    builder.Services.AddScoped<RecomendacaoAtividadeService>();
}
else
{
    mvc.ConfigureApplicationPartManager(manager => manager.FeatureProviders.Add(new OcultarRecomendacaoAtividade()));
}

// Documentacao OpenAPI
builder.Services.AddOpenApi(options =>
{
    // Configuracoes gerais da documentacao
    options.AddDocumentTransformer(
        (document, context, cancellationToken) =>
        {
            document.Info.Title = "Ilumine.Educa API";
            document.Info.Version = "1.0.0";
            document.Info.Description =
                "API da plataforma educacional Ilumine.Educa. " +
                "Autenticacao JWT com validade de 1 hora.";

            // Servidores disponiveis
            document.Servers = new List<OpenApiServer>
            {
                new OpenApiServer
                {
                    Url = "https://ilumine-educa-api-f9cyewdcaaedhjfz.spaincentral-01.azurewebsites.net",
                    Description = "Ambiente Azure"
                },
                new OpenApiServer
                {
                    Url = "https://localhost:7226",
                    Description = "Ambiente de desenvolvimento HTTPS"
                },
                new OpenApiServer
                {
                    Url = "http://localhost:5215",
                    Description = "Ambiente de testes local HTTP"
                }
            };

            var servidoresLocais = document.Servers.Where(
                servidor => Uri.TryCreate(servidor.Url, UriKind.Absolute, out var uri) && uri.IsLoopback).ToList();
            foreach (var caminho in new[] { "/api/ia/perguntar", "/api/ia/recomendar-atividade" })
            {
                if (document.Paths?.TryGetValue(caminho, out var rota) == true &&
                    rota.Operations?.TryGetValue(HttpMethod.Post, out var operacao) == true)
                {
                    operacao.Servers = servidoresLocais;
                }
            }

            // Esquema de autenticacao JWT
            document.Components ??= new OpenApiComponents();

            document.Components.SecuritySchemes ??=
                new Dictionary<string, IOpenApiSecurityScheme>();

            document.Components.SecuritySchemes["Bearer"] =
                new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Informe o token recebido no login."
                };

            return Task.CompletedTask;
        });

    // Configuracoes das operacoes
    options.AddOperationTransformer(
        (operation, context, cancellationToken) =>
        {
            var metadata =
                context.Description.ActionDescriptor.EndpointMetadata;

            bool exigeAutenticacao =
                metadata.OfType<IAuthorizeData>().Any();

            bool permiteAnonimo =
                metadata.OfType<IAllowAnonymous>().Any();

            // Identificar endpoints protegidos
            if (exigeAutenticacao && !permiteAnonimo)
            {
                operation.Security ??=
                    new List<OpenApiSecurityRequirement>();

                operation.Security.Add(
                    new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(
                            "Bearer", context.Document)] = []
                    });
            }

            // Documentar os dois formatos de erro
            // no cadastro de criancas
            if (context.Description.HttpMethod == "POST" &&
                string.Equals(
                    context.Description.RelativePath,
                    "api/Crianca",
                    StringComparison.OrdinalIgnoreCase) &&
                operation.Responses?.TryGetValue(
                    "400", out var resposta400) == true &&
                resposta400 is OpenApiResponse erro400 &&
                erro400.Content != null)
            {
                erro400.Description =
                    "Dados invalidos ou idade fora da faixa de 4 a 14 anos.";

                foreach (var media in erro400.Content.Values)
                {
                    if (media is OpenApiMediaType tipo)
                    {
                        tipo.Schema = new OpenApiSchema
                        {
                            AnyOf = new List<IOpenApiSchema>
                            {
                                new OpenApiSchemaReference(
                                    "ValidationProblemDetails",
                                    context.Document),

                                new OpenApiSchemaReference(
                                    "MensagemRespostaDTO",
                                    context.Document)
                            }
                        };
                    }
                }
            }

            // Documentar application/problem+json
            // nos erros de validacao
            if (operation.Responses?.TryGetValue(
                    "400", out var respostaValidacao) == true &&
                respostaValidacao is OpenApiResponse erroValidacao &&
                erroValidacao.Content != null)
            {
                erroValidacao.Content["application/problem+json"] =
                    new OpenApiMediaType
                    {
                        Schema = new OpenApiSchemaReference(
                            "ValidationProblemDetails",
                            context.Document)
                    };
            }

            if (context.Description.HttpMethod == "POST" &&
                string.Equals(context.Description.RelativePath, "api/ia/perguntar", StringComparison.OrdinalIgnoreCase) &&
                operation.Responses is { } respostasLume)
            {
                if (respostasLume.TryGetValue("404", out var respostaLume404) && respostaLume404 is OpenApiResponse erroLume404)
                {
                    erroLume404.Description =
                        "IA desabilitada, responsável fora da lista no modo restrito, criança inexistente ou criança de outro responsável.";
                }

                if (respostasLume.TryGetValue("400", out var respostaLume400) && respostaLume400 is OpenApiResponse erroLume400 &&
                    erroLume400.Content is { } conteudo400)
                {
                    erroLume400.Description = "Entrada inválida ou conteúdo bloqueado pelo Lume.";
                    conteudo400["application/json"] = new OpenApiMediaType
                    {
                        Schema = new OpenApiSchemaReference("MensagemRespostaDTO", context.Document)
                    };
                }
            }

            // Documentar respostas de autenticacao
            if (exigeAutenticacao && !permiteAnonimo &&
                operation.Responses?.TryGetValue(
                    "401", out var resposta401) == true &&
                resposta401 is OpenApiResponse erro401)
            {
                erro401.Description =
                    "Token ausente, invalido ou expirado. " +
                    "A resposta pode apresentar corpo vazio.";

                if (string.Equals(
                    context.Description.RelativePath,
                    "api/Responsavel/perfil",
                    StringComparison.OrdinalIgnoreCase))
                {
                    erro401.Description +=
                        " Tambem pode retornar uma mensagem " +
                        "quando o responsavel nao for identificado.";

                    if (erro401.Content != null)
                    {
                        foreach (var media in erro401.Content.Values)
                        {
                            if (media is OpenApiMediaType tipo)
                            {
                                tipo.Schema = new OpenApiSchemaReference(
                                    "MensagemRespostaDTO",
                                    context.Document);
                            }
                        }
                    }
                }
            }

            return Task.CompletedTask;
        });
});

// INTELIGÊNCIA ARTIFICIAL - MICROSOFT FOUNDRY

builder.Services.TryAddSingleton<TokenCredential>(_ =>
{
    if (builder.Environment.IsDevelopment())
    {
        return new AzureCliCredential();
    }

    return new ManagedIdentityCredential(
        ManagedIdentityId.SystemAssigned);
});

builder.Services.AddHttpClient<InteligenciaArtificialService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
    client.MaxResponseContentBufferSize = 1_048_576;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
  .RemoveAllLoggers();

// RATE LIMITING

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(ProtecaoHttp.LimiteLogin, context => ProtecaoHttp.LimitePorEndereco(context, limiteLogin));
    options.AddPolicy(ProtecaoHttp.LimiteCadastro, context => ProtecaoHttp.LimitePorEndereco(context, limiteCadastro));
    options.OnRejected = (context, _) =>
    {
        var politica = context.HttpContext.GetEndpoint()?.Metadata
            .GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
        if (politica is ProtecaoHttp.LimiteLogin or ProtecaoHttp.LimiteCadastro &&
            context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var intervalo))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((long)Math.Ceiling(intervalo.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        return ValueTask.CompletedTask;
    };

    // Limite global da IA
    options.GlobalLimiter =
        PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var policy = context.GetEndpoint()?.Metadata
                .GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;

            if (acessoIa.Habilitada && policy == ProtecaoHttp.LimiteIA)
            {
                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: "LumeGlobal",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromHours(24),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            }

            return RateLimitPartition.GetNoLimiter("SemLimiteGlobal");
        });

    // Limite individual por usuario
    options.AddPolicy(ProtecaoHttp.LimiteIA, context =>
    {
        var usuarioId =
            context.User.FindFirst("sub")?.Value
            ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? "sem-identificador";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: usuarioId,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
});

// INICIALIZACAO DA APLICACAO

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (configurarProxies)
{
    app.UseForwardedHeaders();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseCors("Frontend");

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception erro) when (!context.Response.HasStarted && erro is (DbUpdateException or SqlException))
    {
        app.Logger.LogError("Falha de persistência. Tipo técnico: {TipoFalha}.", erro.GetType().Name);
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    }
});

app.UseAuthentication();
app.UseAuthorization();

if (acessoIa.Habilitada)
{
    app.Use(async (context, next) =>
    {
        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == ProtecaoHttp.LimiteIA)
        {
            if (!int.TryParse(context.User.FindFirst("sub")?.Value, out var responsavelId) || responsavelId <= 0)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            var acao = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>();
            var acessoAmpliado = acessoIa.PermiteTodosAutenticadosNoLume &&
                acao?.ControllerTypeInfo.AsType() == typeof(InteligenciaArtificialController) &&
                acao.ActionName == nameof(InteligenciaArtificialController.Perguntar);

            if (!acessoAmpliado && !acessoIa.Permite(responsavelId))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }
        await next();
    });
}

app.UseRateLimiter();

app.MapControllers();

app.Run();
