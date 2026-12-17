using CommunityToolkit.Mvvm.ComponentModel;
using NuralGridTest.Core;
using NuralGridTest.WinUI.Simulation;

namespace NuralGridTest.WinUI.ViewModels;

public sealed class CellViewModel(Cell cell, ReplayGrowth growth, CellProfile profile) : ObservableObject
{
    public Cell Cell { get; } = cell;
    public ReplayGrowth Growth { get; } = growth;
    public int Id => Cell.ID;
    public string RoleText => profile.Role.ToString();
    public string BiasText => profile.Role == CellRole.Input ? "-" : $"({profile.XBias:F2}, {profile.YBias:F2})";
    public string PositionText => $"({Cell.Position.X}, {Cell.Position.Y})";
    public int Energy => Cell.GrowthEnergy;
    public string MatrixSize => $"{Cell.Weights.Rows} x {Cell.Weights.Columns}";
    public string CurrentValueText => Cell.Value.ToString("G9");
    public string NextValueText => Cell.NextValue.ToString("G9");
    public int GrowthPointCount => Growth.ConnectorPoints.Count;
    public string State => Growth.Status switch
    {
        GrowthStatusEnum.Stopped when profile.Role == CellRole.Input => "Stopped (input)",
        GrowthStatusEnum.LookingForNextCell => "Finding target",
        GrowthStatusEnum.Growing => "Growing",
        GrowthStatusEnum.Stopped => "Stopped",
        _ => throw new InvalidOperationException("Unknown cell growth status.")
    };
    public string Target => Growth.Status == GrowthStatusEnum.Growing ? $"#{Growth.NextCell}" : "-";
    public string Inputs => Cell.Inputs.Count == 0 ? "-" : string.Join(", ", Cell.Inputs.Select(id => $"#{id}"));

    public void Refresh()
    {
        OnPropertyChanged(nameof(Energy));
        OnPropertyChanged(nameof(GrowthPointCount));
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(Target));
        OnPropertyChanged(nameof(Inputs));
        OnPropertyChanged(nameof(CurrentValueText));
        OnPropertyChanged(nameof(NextValueText));
    }
}
