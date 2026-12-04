using Microsoft.ML.Data;

namespace Biblioteca.Models;

public class GenrePrediction
{
    [ColumnName("PredictedLabel")]
    public string Genre { get; set; } = "";

    public float[] Score { get; set; } = [];
}