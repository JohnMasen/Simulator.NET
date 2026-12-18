using System.Drawing;
using NuralGridTest.Core;

namespace NuralGridTest.WinUI.Simulation;

public sealed class ReplayGrowth
{
    public GrowthStatusEnum Status { get; internal set; } = GrowthStatusEnum.LookingForNextCell;
    public int NextCell { get; internal set; }
    public List<Point> ConnectorPoints { get; } = [];
}

public sealed class SimulationReplay
{
    private readonly SimulationRecording recording;
    private Cell[] cells = [];
    private Dictionary<int, ReplayGrowth> growths = [];
    private readonly Dictionary<int, CellProfile> profiles;

    public SimulationReplay(SimulationRecording recording)
    {
        this.recording = recording;
        profiles = recording.InitialCells.ToDictionary(cell => cell.Id, cell => cell.Profile);
        Grid = new CellGrid(recording.Settings.Columns, recording.Settings.Rows);
        Reset();
    }

    public GridSimulationSettings Settings => recording.Settings;
    public CellGrid Grid { get; private set; }
    public IReadOnlyList<Cell> Cells => cells;
    public IReadOnlyDictionary<int, ReplayGrowth> Growths => growths;
    public IReadOnlyDictionary<int, CellProfile> Profiles => profiles;
    public int Steps { get; private set; }
    public int TotalSteps => recording.Frames.Count;
    public bool CanStep => Steps < TotalSteps;
    public int ActiveCellCount => growths.Values.Count(item => item.Status != GrowthStatusEnum.Stopped);
    public int ConnectionCount => cells.Sum(item => item.Inputs.Count);

    public void Reset()
    {
        var activator = new Core.CellActivators.TimedCellActivator();
        cells = recording.InitialCells.Select(initial => new Cell
        {
            ID = initial.Id,
            Position = initial.Position,
            Weights = new WeightsGrid(initial.Weights.ToArray(), initial.WeightColumns),
            Activator = activator,
            GrowthEnergy = initial.Energy,
            Value = initial.Value,
            NextValue = initial.NextValue
        }).ToArray();
        Grid = new CellGrid(Settings.Columns, Settings.Rows);
        foreach (var cell in cells)
        {
            profiles[cell.ID].AddToGrid(Grid, cell);
        }
        growths = cells.ToDictionary(cell => cell.ID, cell => new ReplayGrowth
        {
            Status = profiles[cell.ID].Role == CellRole.Input ? GrowthStatusEnum.Stopped : GrowthStatusEnum.LookingForNextCell
        });
        Steps = 0;
    }

    public bool Step()
    {
        if (!CanStep)
        {
            return false;
        }
        foreach (var change in recording.Frames[Steps])
        {
            var cell = cells[change.Id - 1];
            var growth = growths[change.Id];
            cell.GrowthEnergy = change.Energy;
            cell.Value = change.Value;
            cell.NextValue = change.NextValue;
            growth.Status = change.Status;
            growth.NextCell = change.NextCell;
            if (change.AddedPoint is { } point)
            {
                growth.ConnectorPoints.Add(point);
            }
            if (change.AddedInput is { } input)
            {
                if (change.AddedInputWeight is not { } weight)
                {
                    throw new InvalidOperationException("A recorded input is missing its connection weight.");
                }
                cell.Inputs.Add(input);
                cell.InputWeights.Add(weight);
            }
            else if (change.AddedInputWeight.HasValue)
            {
                throw new InvalidOperationException("A recorded connection weight has no input.");
            }
        }
        Steps++;
        return true;
    }
}
