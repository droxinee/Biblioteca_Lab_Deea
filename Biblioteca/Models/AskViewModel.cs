using System.ComponentModel.DataAnnotations;

namespace Biblioteca.Models;

public class AskViewModel
{
    [Display(Name = "Întrebarea")]
    public string? Question { get; set; }
    public string Mode { get; set; } = "clasic";   // <-- ADAUGĂ DOAR ACEASTĂ LINIE

    public string? Answer { get; set; }

    public List<DocumentHit> Sources { get; set; } = [];

    public long Milliseconds { get; set; }
}
