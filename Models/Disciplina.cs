using System;
using System.Collections.Generic;

namespace IlumineEduca_backend.Models;

public partial class Disciplina
{
    public int Id { get; set; }

    public string Nome { get; set; } = null!;

    public string Descricao { get; set; } = null!;

    public int QuantidadeFases { get; set; }

    public virtual ICollection<Fase> Fases { get; set; } = new List<Fase>();
}
