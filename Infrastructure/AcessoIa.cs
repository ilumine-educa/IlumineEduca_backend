namespace IlumineEduca_backend.Infrastructure;

public sealed class AcessoIa
{
    private readonly HashSet<int> _responsaveis = [];
    private int _chamadasRestantes;

    public AcessoIa(IConfiguration configuracao)
    {
        Habilitada = configuracao.GetValue("IA:Enabled", false);
        ProvedorHabilitado = Habilitada && configuracao.GetValue("Foundry:Enabled", false);
        if (!Habilitada)
        {
            return;
        }

        PermiteTodosAutenticadosNoLume =
            bool.TryParse(configuracao["IA:AllowAllAuthenticated"], out var permiteTodos) && permiteTodos;

        var ids = configuracao["IA:AllowedResponsavelIds"]?.Split(',', StringSplitOptions.TrimEntries) ?? [];
        foreach (var id in ids)
        {
            if (!int.TryParse(id, out var responsavelId) || responsavelId <= 0)
            {
                throw new InvalidOperationException("IA:AllowedResponsavelIds deve conter IDs inteiros positivos.");
            }
            _responsaveis.Add(responsavelId);
        }

        if (_responsaveis.Count == 0)
        {
            throw new InvalidOperationException("IA:AllowedResponsavelIds é obrigatório quando a IA está habilitada.");
        }

        _chamadasRestantes = configuracao.GetValue("IA:MaxProviderCalls", 12);
        if (_chamadasRestantes is < 1 or > 100)
        {
            throw new InvalidOperationException("IA:MaxProviderCalls deve estar entre 1 e 100.");
        }

        var segundos = configuracao.GetValue("IA:RecommendationTimeoutSeconds", 8);
        if (segundos is < 1 or > 30)
        {
            throw new InvalidOperationException("IA:RecommendationTimeoutSeconds deve estar entre 1 e 30.");
        }
        PrazoRecomendacao = TimeSpan.FromSeconds(segundos);
    }

    public bool Habilitada { get; }
    public bool PermiteTodosAutenticadosNoLume { get; }
    public bool ProvedorHabilitado { get; }
    public TimeSpan PrazoRecomendacao { get; }
    public bool Permite(int responsavelId) => _responsaveis.Contains(responsavelId);

    public bool TentarReservarChamada()
    {
        var restantes = Volatile.Read(ref _chamadasRestantes);
        while (restantes > 0)
        {
            var anterior = Interlocked.CompareExchange(ref _chamadasRestantes, restantes - 1, restantes);
            if (anterior == restantes)
            {
                return true;
            }
            restantes = anterior;
        }
        return false;
    }
}
