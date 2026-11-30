using IlumineEduca_backend.Data;
using IlumineEduca_backend.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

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
        policy.WithOrigins("http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod();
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
builder.Services.AddControllers();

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

// Inicializacao da aplicacao
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors("Frontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
