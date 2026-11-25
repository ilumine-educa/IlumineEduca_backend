using System;
using System.Collections.Generic;

namespace IlumineEduca_backend.Models;

public partial class Acessibilidade
{
    public int Id { get; set; }

    public bool FonteAmpliada { get; set; }

    public bool DarkMode { get; set; }

    public bool CoresQuentes { get; set; }

    public bool Audio { get; set; }

    public DateOnly DataMudanca { get; set; }

    public int CriancaId { get; set; }

    public virtual Crianca Crianca { get; set; } = null!;
}
