using System.Drawing;
using NuralGridTest.Core;
using NuralGridTest.Core.CellGrowthRules;

namespace NuralGridTest.WinUI.Simulation;

public sealed record GridSimulationSettings(
    int Columns = 40,
    int Rows = 30,
    int CellCount = 20,
    int GrowthEnergy = 120,
    float XBias = 0.6f,
    float YBias = 0f,
    float DirectionWeight = 1f,
    float DistanceWeight = 1f,
    int TopN = 3,
    int InputCellCount = 1,
    int OutputCellCount = 1,
    WeightMatrix? InitialWeights = null);

public sealed class GridSimulation
{
    public const int MaximumDimension = 100;
    public const int MaximumCellCount = 300;
    public const int MaximumGrowthEnergy = 1000;

    private Cell[] cells = [];
    private Dictionary<int, CellGrowth> growths = [];
    private Dictionary<int, CellProfile> profiles = [];
    private (Point Position, float[] Weights, CellProfile Profile)[] initialCells = [];
    private CellGrid? grid;

    public GridSimulationSettings? Settings { get; private set; }
    public CellGrid Grid => grid ?? throw new InvalidOperationException("Initialize the grid before accessing it.");
    public IReadOnlyList<Cell> Cells => cells;
    public IReadOnlyDictionary<int, CellGrowth> Growths => growths;
    public IReadOnlyDictionary<int, CellProfile> Profiles => profiles;
    public int Steps { get; private set; }
    public bool CanStep => growths.Values.Any(item => item.Status != GrowthStatusEnum.Stopped);
    public int ActiveCellCount => growths.Values.Count(item => item.Status != GrowthStatusEnum.Stopped);
    public int ConnectionCount => cells.Sum(item => item.Inputs.Count);

    internal static void ValidateSettings(GridSimulationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.Columns, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.Columns, MaximumDimension);
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.Rows, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.Rows, MaximumDimension);
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.CellCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.CellCount, Math.Min(MaximumCellCount, settings.Columns * settings.Rows));
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.InputCellCount, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.InputCellCount, settings.Rows);
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.OutputCellCount, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.OutputCellCount, settings.Rows);
        int processingCount = settings.CellCount - settings.InputCellCount - settings.OutputCellCount;
        if (processingCount < 0 || processingCount > (settings.Columns - 2) * settings.Rows)
        {
            throw new ArgumentException("Input and output counts must fit the total; processing cells must fit the interior columns.", nameof(settings));
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.GrowthEnergy, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.GrowthEnergy, MaximumGrowthEnergy);
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.TopN, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.TopN, MaximumCellCount);
        ValidateBias(settings.XBias, nameof(settings.XBias));
        ValidateBias(settings.YBias, nameof(settings.YBias));
        ValidateWeight(settings.DirectionWeight, nameof(settings.DirectionWeight));
        ValidateWeight(settings.DistanceWeight, nameof(settings.DistanceWeight));
        float totalWeight = settings.DirectionWeight + settings.DistanceWeight;
        if (!float.IsFinite(totalWeight) || totalWeight <= 0f)
        {
            throw new ArgumentException("The total rule weight must be finite and greater than zero.", nameof(settings));
        }
    }

    public void Initialize(GridSimulationSettings settings)
    {
        ValidateSettings(settings);
        int processingCount = settings.CellCount - settings.InputCellCount - settings.OutputCellCount;
        var matrix = settings.InitialWeights ?? WeightMatrix.CreateRandom();
        settings = settings with { InitialWeights = matrix };

        var inputRows = Enumerable.Range(0, settings.Rows).ToArray();
        var outputRows = Enumerable.Range(0, settings.Rows).ToArray();
        var interiorPositions = Enumerable.Range(0, (settings.Columns - 2) * settings.Rows).ToArray();
        Random.Shared.Shuffle(inputRows.AsSpan());
        Random.Shared.Shuffle(outputRows.AsSpan());
        Random.Shared.Shuffle(interiorPositions.AsSpan());
        var positions = inputRows.Take(settings.InputCellCount).Select(row => (new Point(0, row), CellRole.Input))
            .Concat(interiorPositions.Take(processingCount).Select(index =>
                (new Point(index % (settings.Columns - 2) + 1, index / (settings.Columns - 2)), CellRole.Processing)))
            .Concat(outputRows.Take(settings.OutputCellCount).Select(row => (new Point(settings.Columns - 1, row), CellRole.Output)));
        initialCells = positions.Select(item => (item.Item1,
            matrix.Values.ToArray(),
            new CellProfile(item.Item2,
                item.Item2 == CellRole.Processing ? SampleBias(settings.XBias) : 0f,
                item.Item2 == CellRole.Input ? 0f : SampleBias(settings.YBias)))).ToArray();
        Settings = settings;
        Reset();
    }

    public void Reset()
    {
        var settings = Settings ?? throw new InvalidOperationException("Initialize the grid before resetting it.");
        var matrix = settings.InitialWeights ?? throw new InvalidOperationException("The initial weight matrix is missing.");
        cells = initialCells.Select((initial, index) => new Cell
        {
            ID = index + 1,
            Position = initial.Position,
            Weights = new WeightsGrid(initial.Weights.ToArray(), matrix.Columns),
            GrowthEnergy = initial.Profile.Role == CellRole.Input ? 0 : settings.GrowthEnergy
        }).ToArray();
        profiles = cells.ToDictionary(cell => cell.ID, cell => initialCells[cell.ID - 1].Profile);
        grid = new CellGrid(settings.Columns, settings.Rows);
        growths = [];
        foreach (var cell in cells)
        {
            var profile = profiles[cell.ID];
            profile.AddToGrid(grid, cell);
            if (profile.Role == CellRole.Input)
            {
                continue;
            }
            List<(ICellGrowthRule rule, float weight)> rules = [];
            if (settings.DirectionWeight > 0)
            {
                rules.Add((new ScoreByDirection(profile.XBias, profile.YBias), settings.DirectionWeight));
            }
            if (settings.DistanceWeight > 0)
            {
                rules.Add((new DistanceScoreRule(), settings.DistanceWeight));
            }
            growths.Add(cell.ID, new CellGrowth(cell, cells, rules, settings.TopN));
        }
        Steps = 0;
    }

    public bool Step()
    {
        if (Settings is null)
        {
            throw new InvalidOperationException("Initialize the grid before stepping it.");
        }
        if (!CanStep)
        {
            return false;
        }
        foreach (var growth in growths.Values)
        {
            growth.Step();
        }
        Steps++;
        return true;
    }

    private static float SampleBias(float center)
    {
        float spread = 1f - Math.Abs(center);
        return center + (Random.Shared.NextSingle() * 2f - 1f) * spread;
    }

    private static void ValidateBias(float bias, string parameterName)
    {
        if (!float.IsFinite(bias) || bias < -1f || bias > 1f)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Bias must be finite and between -1 and 1.");
        }
    }

    private static void ValidateWeight(float weight, string parameterName)
    {
        if (!float.IsFinite(weight) || weight < 0f)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Rule weights must be finite and nonnegative.");
        }
    }

    // Core's distance rule is internal; reuse its public score transformations without changing Core.
    private sealed class DistanceScoreRule : ICellGrowthRule
    {
        public IEnumerable<CellGrowthData> Execute(Cell currentCell, IEnumerable<Cell> candidates)
        {
            var scores = candidates.Select(item => new CellGrowthData(item.ID,
                Math.Abs(item.Position.X - currentCell.Position.X) + Math.Abs(item.Position.Y - currentCell.Position.Y)));
            return scores.RMSNorm().ReverseBias();
        }
    }
}
