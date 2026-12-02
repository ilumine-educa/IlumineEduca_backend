using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Azure.Core;
using Azure.Identity;
using IlumineEduca_backend.Data;
using IlumineEduca_backend.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

[assembly: HostingStartup(typeof(BackendLocalStartup))]

public sealed class BackendLocalStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices((contexto, services) =>
    {
        var enderecoProvedor = new Uri(contexto.Configuration["Simulacao:Endpoint"]!);
        if (!enderecoProvedor.IsLoopback || enderecoProvedor.Scheme != Uri.UriSchemeHttp)
        {
            throw new InvalidOperationException("O provedor de teste deve estar em HTTP loopback.");
        }
        services.AddSingleton<TokenCredential>(new CredencialFicticia(
            contexto.Configuration["Simulacao:FalharCredencial"] == "true"));
        services.AddHttpClient<InteligenciaArtificialService>()
            .AddHttpMessageHandler(() => new RedirecionarParaProvedorLocal(enderecoProvedor));
        services.AddSingleton<IStartupFilter, VerificacaoServidor>();
    });

    private sealed class RedirecionarParaProvedorLocal(Uri endpoint) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri = endpoint;
            return base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class VerificacaoServidor : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            // O teste não envia chamadas de IA até confirmar o override por esta rota.
            app.Map("/__simulado", probe => probe.Run(context =>
            {
                context.Response.StatusCode = app.ApplicationServices.GetRequiredService<TokenCredential>() is CredencialFicticia
                    ? StatusCodes.Status204NoContent
                    : StatusCodes.Status503ServiceUnavailable;
                return Task.CompletedTask;
            }));
            next(app);
        };
    }
}

public sealed class CredencialFicticia(bool falhar) : TokenCredential
{
    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
        falhar ? throw new AuthenticationFailedException("Marcador-credencial-privada-teste")
            : new("token-ficticio-local", DateTimeOffset.UtcNow.AddMinutes(10));

    public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
        ValueTask.FromResult(GetToken(requestContext, cancellationToken));
}

internal sealed class BackendLocal(Process processo, HttpClient client, ChannelReader<JsonObject> diagnosticos) : IDisposable
{
    public HttpClient Client => client;

    public static async Task<BackendLocal> IniciarAsync(string ambiente, string? enderecoProvedor, string chave,
        string? autorizados, bool usarProvedor = true, int limite = 100, int prazoRecomendacao = 8,
        bool falharCredencial = false, string? permitirTodosNoLume = null)
    {
        using var reserva = new TcpListener(IPAddress.Loopback, 0);
        reserva.Start();
        var endereco = $"http://127.0.0.1:{((IPEndPoint)reserva.LocalEndpoint).Port}";
        reserva.Stop();

        var inicio = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (Path.GetFileNameWithoutExtension(inicio.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            inicio.ArgumentList.Add(typeof(BackendLocal).Assembly.Location);
        }
        inicio.ArgumentList.Add("api");
        inicio.ArgumentList.Add($"--applicationName={typeof(IlumineEducaContext).Assembly.GetName().Name}");
        inicio.ArgumentList.Add($"--environment={ambiente}");
        inicio.ArgumentList.Add($"--urls={endereco}");
        inicio.ArgumentList.Add($"--ConnectionStrings:DefaultConnection={SuiteRecomendacao.ConexaoTeste}");
        inicio.ArgumentList.Add($"--preventHostingStartup={enderecoProvedor is null}");
        if (enderecoProvedor is not null)
        {
            inicio.ArgumentList.Add($"--hostingStartupAssemblies={typeof(BackendLocalStartup).Assembly.GetName().Name}");
            inicio.ArgumentList.Add($"--Simulacao:Endpoint={enderecoProvedor}");
            inicio.ArgumentList.Add($"--Simulacao:FalharCredencial={falharCredencial.ToString().ToLowerInvariant()}");
            inicio.ArgumentList.Add("--Foundry:Endpoint=https://simulacao.services.ai.azure.com/api/projects/local/agents/Lume/endpoint/protocols/openai/responses?api-version=v1");
        }
        inicio.ArgumentList.Add("--Foundry:Scope=https://ai.azure.com/.default");
        inicio.ArgumentList.Add($"--Foundry:Enabled={usarProvedor}");
        inicio.ArgumentList.Add($"--IA:Enabled={autorizados is not null}");
        if (autorizados is not null)
        {
            inicio.ArgumentList.Add($"--IA:AllowedResponsavelIds={autorizados}");
        }
        inicio.ArgumentList.Add($"--IA:MaxProviderCalls={limite}");
        inicio.ArgumentList.Add($"--IA:RecommendationTimeoutSeconds={prazoRecomendacao}");
        inicio.Environment.Remove("IA__AllowAllAuthenticated");
        if (permitirTodosNoLume is not null)
        {
            inicio.Environment["IA__AllowAllAuthenticated"] = permitirTodosNoLume;
        }
        inicio.Environment["Jwt__Key"] = chave;
        inicio.ArgumentList.Add("--Logging:LogLevel:Default=Warning");
        inicio.ArgumentList.Add("--Logging:LogLevel:IlumineEduca_backend.Services.RecomendacaoAtividadeService=Information");
        inicio.ArgumentList.Add("--Logging:Console:FormatterName=json");

        var processo = Process.Start(inicio) ?? throw new InvalidOperationException("Backend de teste indisponível.");
        var diagnosticos = Channel.CreateUnbounded<JsonObject>();
        var stdout = CapturarSaidaAsync(processo.StandardOutput, diagnosticos.Writer);
        var stderr = processo.StandardError.ReadToEndAsync();
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(endereco),
            Timeout = TimeSpan.FromSeconds(enderecoProvedor is null ? 65 : 20)
        };
        var backend = new BackendLocal(processo, client, diagnosticos.Reader);
        try
        {
            for (var i = 0; i < 50; i++)
            {
                if (processo.HasExited)
                {
                    throw new InvalidOperationException($"Backend encerrou com {processo.ExitCode}.\n{await stderr}\n{await stdout}");
                }
                try
                {
                    using var probe = await client.GetAsync(enderecoProvedor is null ? "/api/status" : "/__simulado");
                    if (probe.StatusCode == (enderecoProvedor is null ? HttpStatusCode.OK : HttpStatusCode.NoContent))
                    {
                        return backend;
                    }
                    throw new InvalidOperationException($"Verificação da API local falhou: {(int)probe.StatusCode}.");
                }
                catch (HttpRequestException)
                {
                    await Task.Delay(100);
                }
            }
            throw new TimeoutException("Backend não iniciou.");
        }
        catch
        {
            backend.Dispose();
            throw;
        }
    }

    public async Task<JsonObject> LerDiagnosticoAsync()
    {
        using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        return await diagnosticos.ReadAsync(prazo.Token);
    }

    private static async Task<string> CapturarSaidaAsync(StreamReader saida, ChannelWriter<JsonObject> diagnosticos)
    {
        var texto = new StringBuilder();
        try
        {
            while (await saida.ReadLineAsync() is { } linha)
            {
                texto.AppendLine(linha);
                if (linha.StartsWith('{') && JsonNode.Parse(linha) is JsonObject log &&
                    log["EventId"]?.GetValue<int>() == 4101 && log["State"] is JsonObject estado)
                {
                    diagnosticos.TryWrite(estado);
                }
            }
            diagnosticos.TryComplete();
            return texto.ToString();
        }
        catch (Exception erro)
        {
            diagnosticos.TryComplete(erro);
            throw;
        }
    }

    public void Dispose()
    {
        client.Dispose();
        if (!processo.HasExited)
        {
            processo.Kill(entireProcessTree: true);
            processo.WaitForExit();
        }
        processo.Dispose();
    }
}
