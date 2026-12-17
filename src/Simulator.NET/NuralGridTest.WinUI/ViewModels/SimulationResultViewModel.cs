using NuralGridTest.WinUI.Simulation;

namespace NuralGridTest.WinUI.ViewModels;

public sealed class SimulationResultViewModel(int number, SimulationRecording recording)
{
    public SimulationRecording Recording { get; } = recording;
    public string Name => $"Simulation #{number}";
    public string Elapsed => $"{Recording.ElapsedMilliseconds:F2} ms";
    public int Connections => Recording.ConnectionCount;
    public int Steps => Recording.Frames.Count;
    public string ValidityText => Recording.Validity.IsValid ? "Valid" : "Invalid";
    public string ValiditySummary => Recording.Validity.Summary;
    public string ValidityDetails => Recording.Validity.Details;
    public string Configuration => $"{Recording.Settings.Columns} x {Recording.Settings.Rows}, {Recording.Settings.CellCount} cells "
        + $"({Recording.Settings.InputCellCount} input, {Recording.Settings.CellCount - Recording.Settings.InputCellCount - Recording.Settings.OutputCellCount} processing, "
        + $"{Recording.Settings.OutputCellCount} output), energy {Recording.Settings.GrowthEnergy}; "
        + $"weights {Recording.InitialCells[0].Weights.Length / Recording.InitialCells[0].WeightColumns} x {Recording.InitialCells[0].WeightColumns}";
}
