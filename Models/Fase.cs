using System;
using System.Collections.Generic;

namespace IlumineEduca_backend.Models;

public partial class Fase
{
    public int Id { get; set; }

    public int DisciplinaId { get; set; }

    public string Nome { get; set; } = null!;

    public int Acertos { get; set; }

    public int Erros { get; set; }

    public virtual ICollection<Atividade> Atividades { get; set; } = new List<Atividade>();

    public virtual Disciplina Disciplina { get; set; } = null!;
}
