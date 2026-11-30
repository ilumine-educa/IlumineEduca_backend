using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Azure.Core;
using IlumineEduca_backend.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

[assembly: HostingStartup(typeof(BackendLocalStartup))]

public sealed class BackendLocalStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.AddSingleton<TokenCredential, CredencialFicticia>();
        services.AddSingleton<IStartupFilter, VerificacaoServidor>();
    });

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

public sealed class CredencialFicticia : TokenCredential
{
    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
        new("token-ficticio-local", DateTimeOffset.UtcNow.AddMinutes(10));

    public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
        ValueTask.FromResult(GetToken(requestContext, cancellationToken));
}

internal sealed class BackendLocal(Process processo, HttpClient client) : IDisposable
{
    public HttpClient Client => client;

    public static async Task<BackendLocal> IniciarAsync(string ambiente, string enderecoProvedor, string chave)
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
        inicio.ArgumentList.Add($"--hostingStartupAssemblies={typeof(BackendLocalStartup).Assembly.GetName().Name}");
        inicio.ArgumentList.Add("--preventHostingStartup=false");
        inicio.ArgumentList.Add($"--ConnectionStrings:DefaultConnection={SuiteRecomendacao.ConexaoTeste}");
        inicio.ArgumentList.Add($"--Foundry:Endpoint={enderecoProvedor}");
        inicio.ArgumentList.Add("--Foundry:Scope=local.simulado");
        inicio.ArgumentList.Add($"--Jwt:Key={chave}");
        inicio.ArgumentList.Add("--Logging:LogLevel:Default=Warning");

        var processo = Process.Start(inicio) ?? throw new InvalidOperationException("Backend de teste indisponível.");
        var stdout = processo.StandardOutput.ReadToEndAsync();
        var stderr = processo.StandardError.ReadToEndAsync();
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(endereco),
            Timeout = TimeSpan.FromSeconds(20)
        };
        var backend = new BackendLocal(processo, client);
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
                    using var probe = await client.GetAsync("/__simulado");
                    if (probe.StatusCode == HttpStatusCode.NoContent)
                    {
                        return backend;
                    }
                    throw new InvalidOperationException($"Override do provedor local indisponível: {(int)probe.StatusCode}.");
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
