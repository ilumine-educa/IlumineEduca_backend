using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;

namespace IlumineEduca_backend.Services;

internal sealed class DiagnosticoRecomendacaoFoundry
{
    private static readonly EventId EventoResultado = new(4101, "RecomendacaoFoundry");
    private readonly Guid _operacaoId = Guid.NewGuid();
    private readonly long _inicio = Stopwatch.GetTimestamp();
    private long _inicioHttp;
    private long _fimEnvio;
    private long _fimEsperaCabecalhos;
    private long _fimLeitura;

    public string Etapa { get; set; } = "Preparacao";
    public string? Motivo { get; set; }
    public double? CredencialMs { get; set; }
    public int? StatusHttpRemoto { get; set; }

    public HttpContent CriarConteudo(byte[] dados) => new ConteudoMedido(dados, this);

    public void IniciarEnvio()
    {
        Etapa = "EnvioHttp";
        _inicioHttp = Stopwatch.GetTimestamp();
    }

    public void EncerrarEsperaCabecalhos() => _fimEsperaCabecalhos = Stopwatch.GetTimestamp();
    public void EncerrarLeitura() => _fimLeitura = Stopwatch.GetTimestamp();

    public void Registrar(ILogger logger, string resultado)
    {
        var fimEnvio = Volatile.Read(ref _fimEnvio);
        var etapa = Etapa == "EnvioHttp" && fimEnvio != 0 ? "AguardandoCabecalhos" : Etapa;
        logger.LogInformation(EventoResultado,
            "Diagnóstico da recomendação do Foundry. OperacaoId={OperacaoId} Resultado={Resultado} " +
            "Motivo={Motivo} Etapa={Etapa} StatusHttpRemoto={StatusHttpRemoto} CredencialMs={CredencialMs} " +
            "AteCabecalhosMs={AteCabecalhosMs} EnvioMs={EnvioMs} EsperaCabecalhosMs={EsperaCabecalhosMs} " +
            "LeituraRespostaMs={LeituraRespostaMs} RespostaMs={RespostaMs} TotalMs={TotalMs}",
            _operacaoId, resultado, Motivo, etapa, StatusHttpRemoto, CredencialMs,
            Duracao(_inicioHttp, _fimEsperaCabecalhos), Duracao(_inicioHttp, fimEnvio),
            Duracao(fimEnvio, _fimEsperaCabecalhos), Duracao(_fimEsperaCabecalhos, _fimLeitura),
            Duracao(fimEnvio, _fimLeitura == 0 ? _fimEsperaCabecalhos : _fimLeitura),
            Duracao(_inicio, Stopwatch.GetTimestamp()));
    }

    private static double? Duracao(long inicio, long fim) =>
        inicio != 0 && fim >= inicio ? Stopwatch.GetElapsedTime(inicio, fim).TotalMilliseconds : null;

    private sealed class ConteudoMedido : HttpContent
    {
        private readonly byte[] _dados;
        private readonly DiagnosticoRecomendacaoFoundry _diagnostico;

        public ConteudoMedido(byte[] dados, DiagnosticoRecomendacaoFoundry diagnostico)
        {
            _dados = dados;
            _diagnostico = diagnostico;
            Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _dados.Length;
            return true;
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context,
            CancellationToken cancellationToken)
        {
            await stream.WriteAsync(_dados.AsMemory(), cancellationToken);
            Volatile.Write(ref _diagnostico._fimEnvio, Stopwatch.GetTimestamp());
        }
    }
}
