using System;
using System.Collections.Generic;

namespace IlumineEduca_backend.Models;

public partial class Atividade
{
    public int Id { get; set; }

    public int? CriancaId { get; set; }

    public int FaseId { get; set; }

    public string Nome { get; set; } = null!;

    public string Habilidade { get; set; } = null!;

    public string Descricao { get; set; } = null!;

    public TimeOnly DuracaoMinutos { get; set; }

    public string NivelDificuldade { get; set; } = null!;

    public virtual Crianca? Crianca { get; set; }

    public virtual ICollection<DadosUso> DadosUsos { get; set; } = new List<DadosUso>();

    public virtual Fase Fase { get; set; } = null!;
}
