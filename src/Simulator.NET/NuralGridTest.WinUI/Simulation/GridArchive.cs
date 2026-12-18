using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using NuralGridTest.Core;

namespace NuralGridTest.WinUI.Simulation;

public static class GridArchive
{
    private const int FormatVersion = 1;
    private const int MaximumJsonBytes = 256 * 1024 * 1024;
    private const string EntryName = "grid.json";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 32
    };

    public static void Save(string path, SimulationRecording recording)
    {
        ArgumentNullException.ThrowIfNull(recording);
        path = ArchivePath(path);
        var data = new ArchiveData(FormatVersion, recording.Settings, recording.InitialCells.ToArray(),
            recording.Frames.Select(frame => frame.ToArray()).ToArray(), recording.ElapsedMilliseconds);
        string temporary = Path.Combine(Path.GetDirectoryName(path)!, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
            using (var json = archive.CreateEntry(EntryName, CompressionLevel.Optimal).Open())
                JsonSerializer.Serialize(json, data, JsonOptions);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public static SimulationRecording Load(string path)
    {
        path = ArchivePath(path);
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Require(file.Length <= MaximumJsonBytes, "The grid archive exceeds the 256 MiB size limit.");
        using var archive = new ZipArchive(file, ZipArchiveMode.Read);
        Require(archive.Entries.Count == 1 && archive.Entries[0].FullName == EntryName,
            "A cgrid archive must contain exactly one grid.json entry.");
        var entry = archive.Entries[0];
        Require(entry.Length > 0 && entry.Length <= MaximumJsonBytes, "Grid JSON must be between 1 byte and 256 MiB.");
        var bytes = new byte[(int)entry.Length];
        using (var json = entry.Open())
        {
            json.ReadExactly(bytes);
            Require(json.ReadByte() == -1, "Grid JSON exceeds the declared entry length.");
        }
        try
        {
            return Restore(JsonSerializer.Deserialize<ArchiveData>(bytes, JsonOptions)
                ?? throw new InvalidDataException("The grid JSON is empty."));
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Invalid grid JSON: {exception.Message}", exception);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Invalid grid data: {exception.Message}", exception);
        }
    }

    private static SimulationRecording Restore(ArchiveData data)
    {
        Require(data.Version == FormatVersion, $"Unsupported cgrid format version {data.Version}.");
        Require(data.Settings is not null && data.Settings.InitialWeights is not null, "Grid settings and initial weights are required.");
        GridSimulation.ValidateSettings(data.Settings, enforceCellDensity: false);
        var settings = data.Settings;
        Require(double.IsFinite(data.ElapsedMilliseconds) && data.ElapsedMilliseconds >= 0, "Elapsed time must be finite and nonnegative.");
        Require(data.Cells is not null && data.Cells.Length == settings.CellCount, "The cell count does not match the grid settings.");
        Require(data.Frames is not null && data.Frames.Length <= 2 * settings.GrowthEnergy + 2, "Invalid growth frame count.");
        var grid = new CellGrid(settings.Columns, settings.Rows);
        var cells = new Cell[data.Cells.Length];
        var statuses = new GrowthStatusEnum[cells.Length];
        var positions = new HashSet<Point>();
        var activator = new Core.CellActivators.TimedCellActivator();
        for (int index = 0; index < data.Cells.Length; index++)
        {
            var initial = data.Cells[index];
            Require(initial is not null && initial.Id == index + 1, "Cell IDs must be unique and ordered from 1 to the cell count.");
            Require(InGrid(initial.Position, settings) && positions.Add(initial.Position), $"Invalid or duplicate position for cell #{initial.Id}.");
            Require(Enum.IsDefined(initial.Profile.Role) && ValidBias(initial.Profile.XBias) && ValidBias(initial.Profile.YBias), $"Invalid role or growth bias for cell #{initial.Id}.");
            Require(float.IsFinite(initial.Value) && float.IsFinite(initial.NextValue), $"Nonfinite values for cell #{initial.Id}.");
            ValidateWeights(initial.Weights, initial.WeightColumns, initial.Id);
            bool input = initial.Profile.Role == CellRole.Input;
            Require(initial.Energy == (input ? 0 : settings.GrowthEnergy), $"Invalid initial growth energy for cell #{initial.Id}.");
            Require(initial.Profile.Role switch
            {
                CellRole.Input => initial.Position.X == 0 && initial.Profile.XBias == 0 && initial.Profile.YBias == 0,
                CellRole.Output => initial.Position.X == settings.Columns - 1 && initial.Profile.XBias == 0,
                _ => initial.Position.X > 0 && initial.Position.X < settings.Columns - 1
            }, $"Cell #{initial.Id} does not match its role's position or growth constraints.");
            var cell = new Cell
            {
                ID = initial.Id, Position = initial.Position, GrowthEnergy = initial.Energy,
                Weights = new WeightsGrid(initial.Weights.ToArray(), initial.WeightColumns), Value = initial.Value, NextValue = initial.NextValue,
                Activator = activator
            };
            initial.Profile.AddToGrid(grid, cell);
            cells[index] = cell;
            statuses[index] = input ? GrowthStatusEnum.Stopped : GrowthStatusEnum.LookingForNextCell;
        }
        Require(grid.InputCells.Count == settings.InputCellCount && grid.OutputCells.Count == settings.OutputCellCount,
            "Recorded cell roles do not match the grid settings.");
        List<IReadOnlyList<RecordedCellChange>> frames = [];
        foreach (var frame in data.Frames)
        {
            Require(frame is not null && frame.Length > 0 && frame.Length == statuses.Count(status => status != GrowthStatusEnum.Stopped),
                "Each frame must contain exactly the active growing cells.");
            var changed = new HashSet<int>();
            foreach (var change in frame)
            {
                Require(change.Id >= 1 && change.Id <= cells.Length && changed.Add(change.Id), "Invalid or repeated cell ID in a growth frame.");
                int index = change.Id - 1;
                var cell = cells[index];
                Require(statuses[index] != GrowthStatusEnum.Stopped && Enum.IsDefined(change.Status), $"Invalid growth state for cell #{change.Id}.");
                Require(change.NextCell >= 0 && change.NextCell <= cells.Length && change.NextCell != change.Id
                    && (change.Status != GrowthStatusEnum.Growing || change.NextCell > 0), $"Invalid growth target for cell #{change.Id}.");
                Require(change.Energy >= 0 && change.Energy == cell.GrowthEnergy - (change.AddedPoint.HasValue ? 1 : 0), $"Invalid growth energy change for cell #{change.Id}.");
                Require(change.AddedPoint is not { } point || InGrid(point, settings), $"Growth point outside the grid for cell #{change.Id}.");
                Require(float.IsFinite(change.Value) && float.IsFinite(change.NextValue), $"Nonfinite values for cell #{change.Id}.");
                Require(change.AddedInput.HasValue == change.AddedInputWeight.HasValue, $"A connection for cell #{change.Id} is missing its input or weight.");
                if (change.AddedInput is { } source)
                {
                    Require(source >= 1 && source <= cells.Length && source != cell.ID && !cell.Inputs.Contains(source)
                        && change.NextCell == source && change.Status == GrowthStatusEnum.LookingForNextCell
                        && change.AddedPoint == cells[source - 1].Position, $"Invalid completed connection for cell #{change.Id}.");
                    float weight = change.AddedInputWeight!.Value;
                    Require(float.IsFinite(weight) && weight >= 0 && weight <= 1, $"Invalid connection weight for cell #{change.Id}.");
                    cell.Inputs.Add(source);
                    cell.InputWeights.Add(weight);
                }
                cell.GrowthEnergy = change.Energy;
                cell.Value = change.Value;
                cell.NextValue = change.NextValue;
                statuses[index] = change.Status;
            }
            frames.Add(Array.AsReadOnly(frame));
        }
        Require(statuses.All(status => status == GrowthStatusEnum.Stopped), "Only completed growth recordings can be loaded.");
        return new SimulationRecording(settings, data.Cells, frames, data.ElapsedMilliseconds,
            cells.Sum(cell => cell.Inputs.Count), SimulationValidity.Evaluate(grid));
    }

    private static void ValidateWeights(ReadOnlyMemory<float> values, int columns, int id)
    {
        Require(columns >= 1 && columns <= WeightMatrix.MaximumDimension && values.Length > 0
            && values.Length % columns == 0 && values.Length / columns <= WeightMatrix.MaximumDimension,
            $"Invalid weight matrix shape for cell #{id}.");
        foreach (float weight in values.Span)
            Require(float.IsFinite(weight) && weight >= 0 && weight <= 1, $"Invalid matrix weight for cell #{id}.");
    }

    private static bool ValidBias(float value) => float.IsFinite(value) && value >= -1 && value <= 1;
    private static bool InGrid(Point point, GridSimulationSettings settings)
        => point.X >= 0 && point.X < settings.Columns && point.Y >= 0 && point.Y < settings.Rows;

    private static string ArchivePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!string.Equals(Path.GetExtension(path), ".cgrid", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Grid files must use the .cgrid extension.", nameof(path));
        return Path.GetFullPath(path);
    }

    private static void Require([DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    private sealed record ArchiveData(int Version, GridSimulationSettings Settings, RecordedCell[] Cells,
        RecordedCellChange[][] Frames, double ElapsedMilliseconds);
}
