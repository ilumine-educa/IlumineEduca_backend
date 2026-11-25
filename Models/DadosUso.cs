using System;
using System.Collections.Generic;

namespace IlumineEduca_backend.Models;

public partial class DadosUso
{
    public int Id { get; set; }

    public int AtividadeId { get; set; }

    public string NivelJogado { get; set; } = null!;

    public int QuantidadeFasesDesbloqueadas { get; set; }

    public DateTime InicioAtividade { get; set; }

    public DateTime FimAtividade { get; set; }

    public TimeOnly Pausas { get; set; }

    public TimeOnly TempoUso { get; set; }

    public int? CriancaId { get; set; }

    public virtual Atividade Atividade { get; set; } = null!;

    public virtual Crianca? Crianca { get; set; }
}
