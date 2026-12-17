using System.Collections.ObjectModel;

namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class CellGridTests
{
    private readonly CellTestData data = new();

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void GrowCells_WithoutRulesStopsWithoutRoundsOrSideEffects(int configuration)
    {
        var grid = CreateGrowthGrid();
        Dictionary<int, IEnumerable<(ICellGrowthRule rule, float weight)>?> rules = [];
        if (configuration != 0)
        {
            foreach (var cell in new[] { data.Origin, data.RightNear, data.RightMiddle })
                rules.Add(cell.ID, configuration == 1 ? null : []);
        }
        int callbacks = 0;

        var result = grid.GrowCells(rules, 1, null, OnStep);

        Assert.AreEqual(GrowthResultEnum.Stopped, result);
        Assert.AreEqual(0, callbacks);
        foreach (var cell in new[] { data.Origin, data.RightNear, data.RightMiddle })
        {
            Assert.AreEqual(CellTestData.DefaultEnergy, cell.GrowthEnergy);
            Assert.IsEmpty(cell.Inputs);
            Assert.IsEmpty(cell.InputWeights);
            Assert.AreEqual(0, cell.Weights.CurrentIndex);
        }

        void OnStep(int step, ref bool cancel, ReadOnlyCollection<CellGrowth> growths) => callbacks++;
    }

    [TestMethod]
    public void GrowCells_MixedRulesPreservesGrowthObjectsAndConnectsToStoppedCells()
    {
        var grid = CreateGrowthGrid();
        Dictionary<int, IEnumerable<(ICellGrowthRule rule, float weight)>?> rules = new()
        {
            [data.RightNear.ID] = [(data.Rule((data.Origin, 1f)), 1f)],
            [data.RightMiddle.ID] = null
        };
        List<int> steps = [];
        List<int> pointCounts = [];
        CellGrowth[]? previous = null;
        int initializations = 0;

        var result = grid.GrowCells(rules, 1, null, OnStep, OnInitialized);

        Assert.AreEqual(GrowthResultEnum.Stopped, result);
        Assert.AreEqual(1, initializations);
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, steps);
        CollectionAssert.AreEqual(new[] { 0, 1, 2, 2 }, pointCounts);
        CollectionAssert.AreEqual(new[] { data.Origin.ID }, data.RightNear.Inputs);
        Assert.AreEqual(1, data.RightNear.InputWeights.Count);
        CollectionAssert.Contains(new[] { 1f, 11f }, data.RightNear.InputWeights[0]);
        Assert.AreEqual(1, data.RightNear.Weights.CurrentIndex);
        Assert.AreEqual(CellTestData.DefaultEnergy - 2, data.RightNear.GrowthEnergy);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.Origin.GrowthEnergy);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.RightMiddle.GrowthEnergy);
        Assert.IsEmpty(data.Origin.Inputs);
        Assert.IsEmpty(data.RightMiddle.Inputs);

        void OnInitialized(ReadOnlyCollection<CellGrowth> growths)
        {
            initializations++;
            Assert.AreEqual(3, growths.Count);
            IList<CellGrowth> readOnlyGrowths = growths;
            Assert.ThrowsExactly<NotSupportedException>(() => readOnlyGrowths.Clear());
            Assert.AreEqual(GrowthStatusEnum.LookingForNextCell, growths.Single(growth => growth.InnerCell.ID == data.RightNear.ID).Status);
            Assert.AreEqual(GrowthStatusEnum.Stopped, growths.Single(growth => growth.InnerCell.ID == data.Origin.ID).Status);
            Assert.AreEqual(GrowthStatusEnum.Stopped, growths.Single(growth => growth.InnerCell.ID == data.RightMiddle.ID).Status);
            foreach (var growth in growths)
            {
                Assert.IsEmpty(growth.ConnectorPoints);
                Assert.IsEmpty(growth.InnerCell.Inputs);
                Assert.AreEqual(CellTestData.DefaultEnergy, growth.InnerCell.GrowthEnergy);
            }
            previous = growths.ToArray();
        }

        void OnStep(int step, ref bool cancel, ReadOnlyCollection<CellGrowth> growths)
        {
            Assert.AreEqual(1, initializations);
            steps.Add(step);
            Assert.AreEqual(3, growths.Count);
            IList<CellGrowth> readOnlyGrowths = growths;
            Assert.ThrowsExactly<NotSupportedException>(() => readOnlyGrowths.Clear());
            Assert.AreSame(data.Origin, growths.Single(growth => growth.InnerCell.ID == data.Origin.ID).InnerCell);
            Assert.AreSame(data.RightMiddle, growths.Single(growth => growth.InnerCell.ID == data.RightMiddle.ID).InnerCell);
            Assert.AreEqual(GrowthStatusEnum.Stopped, growths.Single(growth => growth.InnerCell.ID == data.Origin.ID).Status);
            Assert.AreEqual(GrowthStatusEnum.Stopped, growths.Single(growth => growth.InnerCell.ID == data.RightMiddle.ID).Status);
            var activeGrowth = growths.Single(growth => growth.InnerCell.ID == data.RightNear.ID);
            Assert.AreSame(data.RightNear, activeGrowth.InnerCell);
            pointCounts.Add(activeGrowth.ConnectorPoints.Count);
            if (previous is not null)
            {
                for (int index = 0; index < previous.Length; index++)
                    Assert.AreSame(previous[index], growths[index]);
            }
            previous = growths.ToArray();
        }
    }

    [TestMethod]
    public void GrowCells_RulesRatherThanRoleDetermineWhetherAnInputCellGrows()
    {
        var grid = CreateGrowthGrid();
        Dictionary<int, IEnumerable<(ICellGrowthRule rule, float weight)>?> rules = new()
        {
            [data.Origin.ID] = [(data.Rule((data.RightNear, 1f)), 1f)]
        };

        var result = grid.GrowCells(rules, 1, null);

        Assert.AreEqual(GrowthResultEnum.Stopped, result);
        CollectionAssert.AreEqual(new[] { data.RightNear.ID }, data.Origin.Inputs);
        Assert.AreEqual(1, data.Origin.InputWeights.Count);
        Assert.AreEqual(CellTestData.DefaultEnergy - 2, data.Origin.GrowthEnergy);
        Assert.IsEmpty(data.RightNear.Inputs);
        Assert.IsEmpty(data.RightMiddle.Inputs);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GrowCells_RespectsStepLimitAndCallbackCancellation(bool requestCancellation)
    {
        var grid = CreateGrowthGrid();
        Dictionary<int, IEnumerable<(ICellGrowthRule rule, float weight)>?> rules = new()
        {
            [data.RightNear.ID] = [(data.Rule((data.Origin, 1f)), 1f)]
        };
        int callbacks = 0;

        var result = grid.GrowCells(rules, 1, requestCancellation ? null : 1, OnStep);

        Assert.AreEqual(requestCancellation ? GrowthResultEnum.Cancelled : GrowthResultEnum.MaxStepsReached, result);
        Assert.AreEqual(1, callbacks);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.RightNear.GrowthEnergy);
        Assert.IsEmpty(data.RightNear.Inputs);

        void OnStep(int step, ref bool cancel, ReadOnlyCollection<CellGrowth> growths)
        {
            callbacks++;
            Assert.AreEqual(1, step);
            var growth = growths.Single(item => item.InnerCell.ID == data.RightNear.ID);
            Assert.AreEqual(GrowthStatusEnum.Growing, growth.Status);
            Assert.AreEqual(data.Origin.ID, growth.NextCell);
            Assert.IsEmpty(growth.ConnectorPoints);
            cancel = requestCancellation;
        }
    }

    [TestMethod]
    public void GrowCells_ZeroStepLimitDoesNotInvokeCallback()
    {
        var grid = CreateGrowthGrid();
        Dictionary<int, IEnumerable<(ICellGrowthRule rule, float weight)>?> rules = new()
        {
            [data.RightNear.ID] = [(data.Rule((data.Origin, 1f)), 1f)]
        };
        int callbacks = 0;

        var result = grid.GrowCells(rules, 1, 0, OnStep);

        Assert.AreEqual(GrowthResultEnum.MaxStepsReached, result);
        Assert.AreEqual(0, callbacks);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.RightNear.GrowthEnergy);
        Assert.IsEmpty(data.RightNear.Inputs);

        void OnStep(int step, ref bool cancel, ReadOnlyCollection<CellGrowth> growths) => callbacks++;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GrowCells_WithoutRoundsStillReportsInitialState(bool zeroStepLimit)
    {
        var grid = CreateGrowthGrid();
        Dictionary<int, IEnumerable<(ICellGrowthRule rule, float weight)>?> rules = [];
        if (zeroStepLimit)
        {
            rules.Add(data.RightNear.ID, [(data.Rule((data.Origin, 1f)), 1f)]);
        }
        int initializations = 0;
        int callbacks = 0;

        var result = grid.GrowCells(rules, 1, zeroStepLimit ? 0 : null, OnStep, OnInitialized);

        Assert.AreEqual(zeroStepLimit ? GrowthResultEnum.MaxStepsReached : GrowthResultEnum.Stopped, result);
        Assert.AreEqual(1, initializations);
        Assert.AreEqual(0, callbacks);

        void OnInitialized(ReadOnlyCollection<CellGrowth> growths)
        {
            initializations++;
            Assert.AreEqual(3, growths.Count);
            Assert.AreEqual(zeroStepLimit ? GrowthStatusEnum.LookingForNextCell : GrowthStatusEnum.Stopped,
                growths.Single(growth => growth.InnerCell.ID == data.RightNear.ID).Status);
            foreach (var growth in growths)
            {
                Assert.IsEmpty(growth.ConnectorPoints);
                Assert.IsEmpty(growth.InnerCell.Inputs);
                Assert.AreEqual(CellTestData.DefaultEnergy, growth.InnerCell.GrowthEnergy);
            }
        }

        void OnStep(int step, ref bool cancel, ReadOnlyCollection<CellGrowth> growths) => callbacks++;
    }

    [TestMethod]
    public void GrowCells_InitializationCancellationPropagatesBeforeAnyRound()
    {
        var grid = CreateGrowthGrid();
        Dictionary<int, IEnumerable<(ICellGrowthRule rule, float weight)>?> rules = new()
        {
            [data.RightNear.ID] = [(data.Rule((data.Origin, 1f)), 1f)]
        };
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        int callbacks = 0;

        var exception = Assert.ThrowsExactly<OperationCanceledException>(() =>
            grid.GrowCells(rules, 1, null, OnStep, _ => cancellation.Token.ThrowIfCancellationRequested()));

        Assert.AreEqual(cancellation.Token, exception.CancellationToken);
        Assert.AreEqual(0, callbacks);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.RightNear.GrowthEnergy);
        Assert.IsEmpty(data.RightNear.Inputs);
        Assert.IsEmpty(data.RightNear.InputWeights);

        void OnStep(int step, ref bool cancel, ReadOnlyCollection<CellGrowth> growths) => callbacks++;
    }

    [TestMethod]
    public void GrowCells_NullRuleDictionaryThrows()
    {
        var grid = CreateGrowthGrid();

        var exception = Assert.ThrowsExactly<ArgumentNullException>(() => grid.GrowCells(null!, 1, null));

        Assert.AreEqual("growthRules", exception.ParamName);
    }

    private CellGrid CreateGrowthGrid()
    {
        var grid = new CellGrid(5, 1);
        grid.InputCells.Add(data.Origin);
        grid.ProcessingCells.Add(data.RightNear);
        grid.OutputCells.Add(data.RightMiddle);
        return grid;
    }

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(0, 1)]
    [DataRow(0, 2)]
    [DataRow(1, 1)]
    [DataRow(1, 2)]
    [DataRow(2, 2)]
    public void Validate_DuplicateIdsReturnFalseAcrossCellCollections(int firstCollection, int secondCollection)
    {
        var grid = new CellGrid(1, 3);
        List<Cell>[] collections = [grid.InputCells, grid.OutputCells, grid.ProcessingCells];
        collections[firstCollection].Add(data.Origin);
        collections[secondCollection].Add(data.DuplicateOriginId);

        var valid = grid.Validate(out var message);

        Assert.IsFalse(valid);
        Assert.AreEqual("Two or more cells have the same ID", message);
    }

    [TestMethod]
    public void Validate_UniqueIdsContinueToConnectivityValidation()
    {
        var grid = new CellGrid(1, 3);
        grid.InputCells.Add(data.Origin);
        grid.OutputCells.Add(data.PositiveY);

        var valid = grid.Validate(out var message);

        Assert.IsFalse(valid);
        Assert.AreEqual($"Output {data.PositiveY.ID} cannot reach any input cell", message);
    }
}
