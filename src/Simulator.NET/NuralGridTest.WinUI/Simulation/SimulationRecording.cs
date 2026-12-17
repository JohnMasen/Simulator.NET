using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Drawing;
using NuralGridTest.Core;

namespace NuralGridTest.WinUI.Simulation;

public sealed record RecordedCell(int Id, Point Position, ReadOnlyMemory<float> Weights, int Energy, CellProfile Profile,
    int WeightColumns, float Value, float NextValue);

public readonly record struct RecordedCellChange(
    int Id, int Energy, GrowthStatusEnum Status, int NextCell, Point? AddedPoint, int? AddedInput,
    float? AddedInputWeight, float Value, float NextValue);

public sealed class SimulationRecording
{
    public GridSimulationSettings Settings { get; }
    public IReadOnlyList<RecordedCell> InitialCells { get; }
    public IReadOnlyList<IReadOnlyList<RecordedCellChange>> Frames { get; }
    public double ElapsedMilliseconds { get; }
    public int ConnectionCount { get; }
    public SimulationValidity Validity { get; }

    internal SimulationRecording(GridSimulationSettings settings, RecordedCell[] initialCells,
        List<IReadOnlyList<RecordedCellChange>> frames, double elapsedMilliseconds, int connectionCount, SimulationValidity validity)
    {
        Settings = settings;
        InitialCells = Array.AsReadOnly(initialCells);
        Frames = frames.AsReadOnly();
        ElapsedMilliseconds = elapsedMilliseconds;
        ConnectionCount = connectionCount;
        Validity = validity;
    }

    public static SimulationRecording Run(GridSimulationSettings settings, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var watch = Stopwatch.StartNew();
        var simulation = new GridSimulation();
        simulation.Initialize(settings);
        var initialCells = simulation.Cells.Select(cell => new RecordedCell(cell.ID, cell.Position,
            cell.Weights.Weights.ToArray(), cell.GrowthEnergy, simulation.Profiles[cell.ID],
            cell.Weights.Columns, cell.Value, cell.NextValue)).ToArray();
        List<IReadOnlyList<RecordedCellChange>> frames = [];
        Dictionary<int, (GrowthStatusEnum Status, int PointCount, int InputCount)> previous = [];
        simulation.GrowCells(OnStep, OnInitialized);
        cancellationToken.ThrowIfCancellationRequested();
        watch.Stop();
        return new SimulationRecording(simulation.Settings ?? throw new InvalidOperationException("Simulation settings are missing."),
            initialCells, frames, watch.Elapsed.TotalMilliseconds, simulation.ConnectionCount, SimulationValidity.Evaluate(simulation.Grid));

        void OnInitialized(ReadOnlyCollection<CellGrowth> growths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var growth in growths)
            {
                previous.Add(growth.InnerCell.ID, (growth.Status, growth.ConnectorPoints.Count, growth.InnerCell.Inputs.Count));
            }
        }

        void OnStep(int step, ref bool cancel, ReadOnlyCollection<CellGrowth> growths)
        {
            cancel = cancellationToken.IsCancellationRequested;
            if (cancel)
            {
                return;
            }
            List<RecordedCellChange> changes = [];
            foreach (var growth in growths)
            {
                var cell = growth.InnerCell;
                var before = previous[cell.ID];
                if (before.Status == GrowthStatusEnum.Stopped)
                {
                    continue;
                }
                if (cell.InputWeights.Count != cell.Inputs.Count)
                {
                    throw new InvalidOperationException("Each input must have exactly one recorded weight.");
                }
                if (growth.ConnectorPoints.Count - before.PointCount > 1 || cell.Inputs.Count - before.InputCount > 1)
                {
                    throw new InvalidOperationException("A growth step added more than one point or input.");
                }
                changes.Add(new RecordedCellChange(cell.ID, cell.GrowthEnergy, growth.Status, growth.NextCell,
                    growth.ConnectorPoints.Count > before.PointCount ? growth.ConnectorPoints[^1] : null,
                    cell.Inputs.Count > before.InputCount ? cell.Inputs[^1] : null,
                    cell.Inputs.Count > before.InputCount ? cell.InputWeights[^1] : null,
                    cell.Value, cell.NextValue));
                previous[cell.ID] = (growth.Status, growth.ConnectorPoints.Count, cell.Inputs.Count);
            }
            frames.Add(changes.AsReadOnly());
        }
    }
}
