using System;
using System.Collections.Generic;

namespace IlumineEduca_backend.Models;

public partial class TermoDeUso
{
    public int Id { get; set; }

    public DateOnly DataConsentimento { get; set; }

    public DateOnly ValidadeConsentimento { get; set; }

    public decimal VersaoConsentimento { get; set; }

    public bool AceitacaoResponsavel { get; set; }

    public int ResponsavelId { get; set; }

    public virtual Responsavel Responsavel { get; set; } = null!;
}
