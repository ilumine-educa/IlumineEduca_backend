using System;
using System.Collections.Generic;

namespace IlumineEduca_backend.Models;

public partial class Responsavel
{
    public int Id { get; set; }

    public string Nome { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string Senha { get; set; } = null!;

    public DateOnly DataCriacao { get; set; }

    public virtual ICollection<Crianca> Criancas { get; set; } = new List<Crianca>();

    public virtual ICollection<TermoDeUso> TermoDeUsos { get; set; } = new List<TermoDeUso>();
}
