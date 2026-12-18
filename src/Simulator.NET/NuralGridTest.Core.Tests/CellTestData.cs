using System.Drawing;

namespace NuralGridTest.Core.Tests;

internal sealed class CellTestData
{
    public const int DefaultEnergy = 64;

    public Cell Origin { get; } = CreateCell(1, 0, 0);
    public Cell RightNear { get; } = CreateCell(2, 2, 0);
    public Cell RightMiddle { get; } = CreateCell(3, 4, 0);
    public Cell RightFar { get; } = CreateCell(4, 6, 0);
    public Cell Left { get; } = CreateCell(5, -2, 0);
    public Cell PositiveY { get; } = CreateCell(6, 0, 2);
    public Cell NegativeY { get; } = CreateCell(7, 0, -2);
    public Cell PositiveDiagonal { get; } = CreateCell(8, 2, 2);
    public Cell MixedDiagonal { get; } = CreateCell(9, 2, -2);
    public Cell NegativeDiagonal { get; } = CreateCell(10, -2, -2);
    public Cell OtherDiagonal { get; } = CreateCell(11, -2, 2);
    public Cell Overlapping { get; } = CreateCell(12, 0, 0);
    public Cell PositiveExtreme { get; } = CreateCell(13, int.MaxValue, int.MaxValue);
    public Cell NegativeExtreme { get; } = CreateCell(14, int.MinValue, int.MinValue);
    public Cell DuplicateOriginId { get; } = CreateCell(1, 0, 2);

    public Cell[] Cells =>
    [
        Origin, RightNear, RightMiddle, RightFar, Left, PositiveY, NegativeY,
        PositiveDiagonal, MixedDiagonal, NegativeDiagonal, OtherDiagonal,
        Overlapping, PositiveExtreme, NegativeExtreme
    ];

    public Cell[] DistanceCandidates => [RightNear, RightMiddle, RightFar];
    public Cell[] AxisCandidates => [RightNear, Left, PositiveY, NegativeY];
    public Cell[] DiagonalCandidates =>
        [PositiveDiagonal, MixedDiagonal, NegativeDiagonal, OtherDiagonal];

    public static float[] WeightValues => [1f, 2f, 3f, 11f, 12f, 13f];

    public CellGrowthData[] Scores(params float[] weights)
    {
        return weights.Select((weight, index) => new CellGrowthData(Cells[index].ID, weight)).ToArray();
    }

    public ICellGrowthRule Rule(params (Cell Cell, float Score)[] scores)
    {
        return new FixedScoreRule(scores.Select(item => new CellGrowthData(item.Cell.ID, item.Score)).ToArray());
    }

    private static Cell CreateCell(int id, int x, int y)
    {
        return new Cell
        {
            ID = id,
            Position = new Point(x, y),
            Weights = new WeightsGrid(WeightValues, 3),
            Activator = new CellActivators.TimedCellActivator(),
            GrowthEnergy = DefaultEnergy
        };
    }

    private sealed class FixedScoreRule(CellGrowthData[] scores) : ICellGrowthRule
    {
        public IEnumerable<CellGrowthData> Execute(Cell currentCell, IEnumerable<Cell> candidates)
        {
            var candidateIDs = candidates.Select(item => item.ID).ToHashSet();
            return scores.Where(item => candidateIDs.Contains(item.CellID)).ToArray();
        }
    }
}
