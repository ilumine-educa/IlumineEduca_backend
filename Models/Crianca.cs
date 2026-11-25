using System;
using System.Collections.Generic;

namespace IlumineEduca_backend.Models;

public partial class Crianca
{
    public int Id { get; set; }

    public string NomeCompleto { get; set; } = null!;

    public DateOnly DataNascimento { get; set; }

    public string? Gosto { get; set; }

    public DateOnly DataCriacaoPerfil { get; set; }

    public TimeOnly TempoIntervalo { get; set; }

    public int Idade { get; set; }

    public int ResponsavelId { get; set; }

    public virtual ICollection<Acessibilidade> Acessibilidades { get; set; } = new List<Acessibilidade>();

    public virtual ICollection<Atividade> Atividades { get; set; } = new List<Atividade>();

    public virtual ICollection<DadosUso> DadosUsos { get; set; } = new List<DadosUso>();

    public virtual Responsavel Responsavel { get; set; } = null!;
}
