namespace NuralGridTest.WinUI.ViewModels;

public sealed record CellPropertyViewModel(string Name, string Value);

public sealed record WeightMatrixRowViewModel(string Label, IReadOnlyList<string> Values);

public sealed record CellConnectionViewModel(int Port, int SourceId, int ReceiverId, int MatrixColumn, float Weight, float Brightness = 0)
{
    public string Source => $"#{SourceId}";
    public string Receiver => $"#{ReceiverId}";
    public string WeightText => Weight.ToString("G9");
    public string BrightnessText => Brightness.ToString("P4");
}
