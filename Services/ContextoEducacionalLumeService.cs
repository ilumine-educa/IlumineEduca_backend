using IlumineEduca_backend.Data;
using Microsoft.EntityFrameworkCore;

namespace IlumineEduca_backend.Services;

internal sealed record ContextoEducacionalLume(
    string? FaixaEtaria,
    string? Interesse,
    HistoricoEducacionalLume? Historico,
    PreferenciasApresentacaoLume? Apresentacao);

internal sealed record HistoricoEducacionalLume(
    string[] DisciplinasPraticadas, string[] AtividadesPraticadas, string[] NiveisDeDificuldade);

internal sealed record PreferenciasApresentacaoLume(bool BlocosCurtos, bool LeituraEmVozAlta);

public sealed class ContextoEducacionalLumeService(IlumineEducaContext context)
{
    private const int LimiteTentativas = 20;
    private const int LimiteCategorias = 3;

    internal async Task<ContextoEducacionalLume?> ConstruirAsync(
        int criancaId, int responsavelId, CancellationToken cancellationToken)
    {
        var criancaAutorizada = context.Criancas.AsNoTracking()
            .Where(crianca => crianca.Id == criancaId && crianca.ResponsavelId == responsavelId);

        if (!await criancaAutorizada.AnyAsync(cancellationToken))
        {
            return null;
        }

        var agora = DateTime.UtcNow;
        var perfil = await criancaAutorizada.Select(crianca => new
        {
            crianca.DataNascimento,
            crianca.Gosto,
            Acessibilidade = crianca.Acessibilidades
                .OrderByDescending(a => a.DataMudanca)
                .ThenByDescending(a => a.Id)
                .Select(a => new { a.FonteAmpliada, a.Audio })
                .FirstOrDefault(),
            Tentativas = crianca.DadosUsos
                .Where(uso => uso.FimAtividade > uso.InicioAtividade && uso.FimAtividade <= agora &&
                    (uso.Atividade.CriancaId == null || uso.Atividade.CriancaId == criancaId))
                .OrderByDescending(uso => uso.FimAtividade)
                .ThenByDescending(uso => uso.Id)
                .Take(LimiteTentativas)
                .Select(uso => new
                {
                    Disciplina = uso.Atividade.Fase.Disciplina.Nome,
                    Atividade = uso.Atividade.Nome,
                    Dificuldade = uso.Atividade.NivelDificuldade
                })
                .ToList()
        }).SingleOrDefaultAsync(cancellationToken);

        if (perfil is null)
        {
            return null;
        }

        var idade = CriancaService.CalcularIdade(perfil.DataNascimento, DateOnly.FromDateTime(agora));
        var faixaEtaria = idade switch
        {
            >= 4 and <= 6 => "4 a 6 anos",
            >= 7 and <= 9 => "7 a 9 anos",
            >= 10 and <= 12 => "10 a 12 anos",
            >= 13 and <= 14 => "13 a 14 anos",
            _ => null
        };

        var disciplinas = SelecionarCategorias(perfil.Tentativas.Select(t => DisciplinaPermitida(t.Disciplina)));
        var atividades = SelecionarCategorias(perfil.Tentativas.Select(t => AtividadePermitida(t.Atividade)));
        var dificuldades = SelecionarCategorias(perfil.Tentativas.Select(t => DificuldadePermitida(t.Dificuldade)));
        var historico = disciplinas.Length + atividades.Length + dificuldades.Length > 0
            ? new HistoricoEducacionalLume(disciplinas, atividades, dificuldades)
            : null;

        var apresentacao = perfil.Acessibilidade is { FonteAmpliada: true } or { Audio: true }
            ? new PreferenciasApresentacaoLume(perfil.Acessibilidade.FonteAmpliada, perfil.Acessibilidade.Audio)
            : null;

        return new ContextoEducacionalLume(faixaEtaria, InteressePermitido(perfil.Gosto), historico, apresentacao);
    }

    private static string[] SelecionarCategorias(IEnumerable<string?> categorias) =>
        categorias.OfType<string>().Distinct(StringComparer.Ordinal).Take(LimiteCategorias).ToArray();

    // Aceita somente o valor completo e devolve uma categoria definida no código.
    private static string? InteressePermitido(string? valor) => valor?.Trim().ToLowerInvariant() switch
    {
        "animais" => "animais",
        "artes" => "artes",
        "espaço" or "espaco" => "espaço",
        "esportes" => "esportes",
        "histórias" or "historias" => "histórias",
        "jogos" => "jogos",
        "matemática" or "matematica" => "matemática",
        "música" or "musica" => "música",
        "natureza" => "natureza",
        "tecnologia" => "tecnologia",
        _ => null
    };

    private static string? DisciplinaPermitida(string valor) => valor.Trim().ToLowerInvariant() switch
    {
        "artes" => "artes",
        "ciências" or "ciencias" => "ciências",
        "geografia" => "geografia",
        "história" or "historia" => "história",
        "inglês" or "ingles" => "inglês",
        "matemática" or "matematica" => "matemática",
        "português" or "portugues" or "língua portuguesa" or "lingua portuguesa" => "língua portuguesa",
        "raciocínio lógico" or "raciocinio logico" => "raciocínio lógico",
        _ => null
    };

    private static string? AtividadePermitida(string valor) => valor.Trim().ToLowerInvariant() switch
    {
        "adição" or "adicao" => "adição",
        "contagem" or "conte e descubra" => "contagem",
        "divisão" or "divisao" => "divisão",
        "escrita" => "escrita",
        "frações" or "fracoes" => "frações",
        "interpretação de texto" or "interpretacao de texto" => "interpretação de texto",
        "leitura" => "leitura",
        "monte a palavra" => "formação de palavras",
        "multiplicação" or "multiplicacao" => "multiplicação",
        "raciocínio lógico" or "raciocinio logico" => "raciocínio lógico",
        "subtração" or "subtracao" => "subtração",
        _ => null
    };

    private static string? DificuldadePermitida(string valor) => valor.Trim().ToLowerInvariant() switch
    {
        "fácil" or "facil" or "básico" or "basico" => "fácil",
        "médio" or "medio" or "intermédio" or "intermedio" => "médio",
        "difícil" or "dificil" or "avançado" or "avancado" => "difícil",
        _ => null
    };
}
