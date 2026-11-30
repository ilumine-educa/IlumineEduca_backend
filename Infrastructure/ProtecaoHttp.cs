using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

namespace IlumineEduca_backend.Infrastructure;

internal static class ProtecaoHttp
{
    public const string LimiteLogin = "LimiteLogin";
    public const string LimiteCadastro = "LimiteCadastro";
    public const string LimiteIA = "LimiteIA";

    public static string[] LerOrigens(IConfiguration configuration)
    {
        return LerLista(configuration["Cors:AllowedOrigins"]).Select(entrada =>
        {
            if (!Uri.TryCreate(entrada, UriKind.Absolute, out var origem) ||
                (origem.Scheme != Uri.UriSchemeHttp && origem.Scheme != Uri.UriSchemeHttps) ||
                origem.HostNameType == UriHostNameType.Basic || origem.HostNameType == UriHostNameType.Unknown ||
                !string.IsNullOrEmpty(origem.UserInfo) || origem.PathAndQuery != "/" || origem.Fragment.Length != 0)
            {
                throw new InvalidOperationException("Cors:AllowedOrigins deve conter somente origens HTTP ou HTTPS.");
            }

            return origem.GetLeftPart(UriPartial.Authority);
        }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public static bool ConfigurarProxies(IServiceCollection services, IConfiguration configuration)
    {
        var proxies = LerLista(configuration["ReverseProxy:KnownProxies"]).Select(entrada =>
        {
            if (!IPAddress.TryParse(entrada, out var ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
            {
                throw new InvalidOperationException("ReverseProxy:KnownProxies deve conter endereços IP explícitos.");
            }

            return Normalizar(ip);
        }).Distinct().ToArray();

        services.PostConfigure<ForwardedHeadersOptions>(options =>
        {
            if (proxies.Length == 0)
            {
                // Impede que a configuração automática habilite cabeçalhos para qualquer remetente.
                if (options.KnownProxies.Count == 0 && options.KnownIPNetworks.Count == 0)
                {
                    options.ForwardedHeaders = ForwardedHeaders.None;
                }
                return;
            }

            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var proxy in proxies)
            {
                options.KnownProxies.Add(proxy);
            }
        });

        return proxies.Length > 0;
    }

    public static RateLimitPartition<string> LimitePorEndereco(HttpContext context, int tentativas)
    {
        var ip = context.Connection.RemoteIpAddress;
        var chave = ip is null ? "sem-endereco" : Normalizar(ip).ToString();

        return RateLimitPartition.GetFixedWindowLimiter(chave, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = tentativas,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }

    public static int LerLimite(IConfiguration configuration, string chave, int padrao)
    {
        var limite = configuration.GetValue(chave, padrao);
        return limite > 0 ? limite : throw new InvalidOperationException($"{chave} deve ser maior que zero.");
    }

    private static string[] LerLista(string? valor) =>
        valor?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    private static IPAddress Normalizar(IPAddress ip) => ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
}
