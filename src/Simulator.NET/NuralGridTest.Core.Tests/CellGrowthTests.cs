using System.Drawing;
using NuralGridTest.Core.CellGrowthRules;

namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class CellGrowthTests
{
    private readonly CellTestData data = new();

    [TestMethod]
    public void Constructor_StartsLookingWithNoConnectorPoints()
    {
        var growth = new CellGrowth(data.Origin, data.Cells, [(data.Rule((data.RightNear, 1f)), 1f)]);

        Assert.AreEqual(GrowthStatusEnum.LookingForNextCell, growth.Status);
        Assert.IsEmpty(growth.ConnectorPoints);
        Assert.IsEmpty(data.Origin.Inputs);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.Origin.GrowthEnergy);
    }

    [TestMethod]
    public void Step_StopsWhenThereAreNoCells()
    {
        var growth = new CellGrowth(data.Origin, [], [(data.Rule((data.RightNear, 1f)), 1f)]);

        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        Assert.IsEmpty(growth.ConnectorPoints);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.Origin.GrowthEnergy);
    }

    [TestMethod]
    public void Step_StopsWhenOnlyTheCurrentCellIsAvailable()
    {
        var growth = new CellGrowth(data.Origin, [data.Origin], [(data.Rule((data.Origin, 1f)), 1f)]);

        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        Assert.IsEmpty(growth.ConnectorPoints);
        Assert.IsEmpty(data.Origin.Inputs);
    }

    [TestMethod]
    public void Step_StopsWhenAllOtherCellsAreAlreadyConnected()
    {
        data.Origin.Inputs.Add(data.RightNear.ID);
        var growth = new CellGrowth(data.Origin, [data.Origin, data.RightNear], [(data.Rule((data.RightNear, 1f)), 1f)]);

        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        CollectionAssert.AreEqual(new[] { data.RightNear.ID }, data.Origin.Inputs);
        Assert.IsEmpty(growth.ConnectorPoints);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void Step_StopsWithoutEnergy(int energy)
    {
        data.Origin.GrowthEnergy = energy;
        var growth = new CellGrowth(data.Origin, [data.RightNear], [(data.Rule((data.RightNear, 1f)), 1f)]);

        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        Assert.AreEqual(energy, data.Origin.GrowthEnergy);
        Assert.IsEmpty(growth.ConnectorPoints);
        Assert.IsEmpty(data.Origin.Inputs);
    }

    [TestMethod]
    public void Step_ExcludesSelfAndExistingInputsBeforeScoring()
    {
        data.Origin.Inputs.Add(data.RightNear.ID);
        var rule = data.Rule((data.Origin, 100f), (data.RightNear, 10f), (data.RightMiddle, 1f));
        var growth = new CellGrowth(data.Origin, [data.Origin, data.RightNear, data.RightMiddle], [(rule, 1f)]);

        growth.Step();

        Assert.AreEqual(data.RightMiddle.ID, growth.NextCell);
        Assert.AreEqual(GrowthStatusEnum.Growing, growth.Status);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.Origin.GrowthEnergy);
        Assert.IsEmpty(growth.ConnectorPoints);
        CollectionAssert.AreEqual(new[] { data.RightNear.ID }, data.Origin.Inputs);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(10)]
    public void Step_OnlySelectsAmongHighestScoringTopN(int topN)
    {
        var rule = data.Rule((data.RightNear, 0.1f), (data.RightMiddle, 0.9f), (data.RightFar, 0.6f));
        var growth = new CellGrowth(data.Origin, data.DistanceCandidates, [(rule, 1f)], topN);
        int[] allowed = topN switch
        {
            1 => [data.RightMiddle.ID],
            2 => [data.RightMiddle.ID, data.RightFar.ID],
            _ => [data.RightNear.ID, data.RightMiddle.ID, data.RightFar.ID]
        };

        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.Growing, growth.Status);
        CollectionAssert.Contains(allowed, growth.NextCell);
    }

    [TestMethod]
    public void Step_AggregatesScoresForEachCandidateAcrossRules()
    {
        var first = data.Rule((data.RightNear, 0.9f), (data.RightMiddle, 0.6f));
        var second = data.Rule((data.RightNear, 0.1f), (data.RightMiddle, 0.6f));
        var growth = new CellGrowth(data.Origin, data.DistanceCandidates, [(first, 1f), (second, 1f)]);

        growth.Step();

        Assert.AreEqual(data.RightMiddle.ID, growth.NextCell);
        Assert.AreEqual(GrowthStatusEnum.Growing, growth.Status);
    }

    [TestMethod]
    [DataRow(3f, 1f, true)]
    [DataRow(1f, 3f, false)]
    [DataRow(0f, 1f, false)]
    [DataRow(1f, 0f, true)]
    [DataRow(30f, 10f, true)]
    public void Step_AppliesEachRulesOwnWeight(float firstWeight, float secondWeight, bool expectNear)
    {
        var first = data.Rule((data.RightNear, 1f), (data.RightMiddle, 0f));
        var second = data.Rule((data.RightNear, 0f), (data.RightMiddle, 1f));
        var growth = new CellGrowth(data.Origin, data.DistanceCandidates, [(first, firstWeight), (second, secondWeight)]);

        growth.Step();

        Assert.AreEqual(expectNear ? data.RightNear.ID : data.RightMiddle.ID, growth.NextCell);
        Assert.AreEqual(GrowthStatusEnum.Growing, growth.Status);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Constructor_WithoutRulesStartsStoppedAndStepsPreserveState(bool nullRules)
    {
        data.Origin.Inputs.Add(data.RightNear.ID);
        data.Origin.InputWeights.Add(0.5f);
        IEnumerable<(ICellGrowthRule rule, float weight)>? rules = nullRules ? null : [];
        var growth = new CellGrowth(data.Origin, data.DistanceCandidates, rules);

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);

        growth.Step();
        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        Assert.IsEmpty(growth.ConnectorPoints);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.Origin.GrowthEnergy);
        Assert.AreEqual(0, growth.NextCell);
        Assert.AreEqual(0, data.Origin.Weights.CurrentIndex);
        CollectionAssert.AreEqual(new[] { data.RightNear.ID }, data.Origin.Inputs);
        CollectionAssert.AreEqual(new[] { 0.5f }, data.Origin.InputWeights);
    }

    [TestMethod]
    public void Step_StopsWhenRulesReturnNoScores()
    {
        var growth = new CellGrowth(data.Origin, data.DistanceCandidates, [(data.Rule(), 1f)]);

        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        Assert.IsEmpty(growth.ConnectorPoints);
        Assert.IsEmpty(data.Origin.Inputs);
    }

    [TestMethod]
    public void Step_ExplicitRandomRuleSelectsAnAvailableUnconnectedCell()
    {
        data.Origin.Inputs.Add(data.RightNear.ID);
        var growth = new CellGrowth(data.Origin, [data.Origin, data.RightNear, data.RightMiddle, data.RightFar],
            [(new ScoreByRandom(), 1f)]);

        growth.Step();

        CollectionAssert.Contains(new[] { data.RightMiddle.ID, data.RightFar.ID }, growth.NextCell);
        Assert.AreEqual(GrowthStatusEnum.Growing, growth.Status);
        Assert.AreEqual(CellTestData.DefaultEnergy, data.Origin.GrowthEnergy);
    }

    [TestMethod]
    [DataRow(2, 0, 1, 0)]
    [DataRow(-2, 0, -1, 0)]
    [DataRow(0, 2, 0, 1)]
    [DataRow(0, -2, 0, -1)]
    public void Step_AlignedGrowthMovesOneUnitAndConsumesOneEnergy(int targetX, int targetY, int nextX, int nextY)
    {
        var target = data.Cells.Single(item => item.Position == new Point(targetX, targetY));
        var growth = new CellGrowth(data.Origin, [target], [(data.Rule((target, 1f)), 1f)]);
        growth.Step();

        growth.Step();

        CollectionAssert.AreEqual(new[] { new Point(nextX, nextY) }, growth.ConnectorPoints);
        Assert.AreEqual(CellTestData.DefaultEnergy - 1, data.Origin.GrowthEnergy);
        Assert.AreEqual(GrowthStatusEnum.Growing, growth.Status);
        Assert.IsEmpty(data.Origin.Inputs);
    }

    [TestMethod]
    public void Step_DiagonalGrowthReducesManhattanDistanceOnEveryStep()
    {
        var target = data.PositiveDiagonal;
        var growth = new CellGrowth(data.Origin, [target], [(data.Rule((target, 1f)), 1f)]);
        growth.Step();
        var previous = data.Origin.Position;

        for (int step = 1; step <= 4; step++)
        {
            growth.Step();

            var current = growth.ConnectorPoints.Last();
            Assert.AreEqual(step, growth.ConnectorPoints.Count);
            Assert.AreEqual(1, Math.Abs(current.X - previous.X) + Math.Abs(current.Y - previous.Y));
            Assert.AreEqual(4 - step, Math.Abs(target.Position.X - current.X) + Math.Abs(target.Position.Y - current.Y));
            Assert.AreEqual(CellTestData.DefaultEnergy - step, data.Origin.GrowthEnergy);
            Assert.AreEqual(step == 4 ? GrowthStatusEnum.LookingForNextCell : GrowthStatusEnum.Growing, growth.Status);
            previous = current;
        }
        Assert.AreEqual(target.Position, growth.ConnectorPoints.Last());
        CollectionAssert.AreEqual(new[] { target.ID }, data.Origin.Inputs);
    }

    [TestMethod]
    public void Step_InsufficientEnergyDoesNotCreateAnUnfinishedConnection()
    {
        data.Origin.GrowthEnergy = 2;
        var growth = new CellGrowth(data.Origin, [data.RightFar], [(data.Rule((data.RightFar, 1f)), 1f)]);
        growth.Step();
        growth.Step();
        growth.Step();

        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        Assert.AreEqual(0, data.Origin.GrowthEnergy);
        CollectionAssert.AreEqual(new[] { new Point(1, 0), new Point(2, 0) }, growth.ConnectorPoints);
        Assert.IsEmpty(data.Origin.Inputs);
    }

    [TestMethod]
    public void Step_LastEnergyCanCompleteAConnection()
    {
        data.Origin.GrowthEnergy = 2;
        var growth = new CellGrowth(data.Origin, [data.RightNear], [(data.Rule((data.RightNear, 1f)), 1f)]);
        growth.Step();
        growth.Step();

        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.LookingForNextCell, growth.Status);
        Assert.AreEqual(0, data.Origin.GrowthEnergy);
        Assert.AreEqual(data.RightNear.Position, growth.ConnectorPoints.Last());
        CollectionAssert.AreEqual(new[] { data.RightNear.ID }, data.Origin.Inputs);
    }

    [TestMethod]
    public void Step_NewBranchStartsFromAnExistingConnectorPoint()
    {
        var growth = new CellGrowth(data.Origin, [data.RightFar], [(data.Rule((data.RightFar, 1f)), 1f)]);
        growth.ConnectorPoints.Add(data.RightMiddle.Position);
        growth.Step();

        growth.Step();

        CollectionAssert.AreEqual(new[] { data.RightMiddle.Position, new Point(5, 0) }, growth.ConnectorPoints);
        Assert.AreEqual(CellTestData.DefaultEnergy - 1, data.Origin.GrowthEnergy);
        Assert.AreEqual(GrowthStatusEnum.Growing, growth.Status);
    }

    [TestMethod]
    public void Step_CompletesMultipleConnectionsWithoutSelectingThemAgain()
    {
        var rule = data.Rule((data.RightNear, 1f), (data.RightMiddle, 0.5f));
        var growth = new CellGrowth(data.Origin, [data.Origin, data.RightNear, data.RightMiddle], [(rule, 1f)]);

        for (int step = 0; step < 20 && growth.Status != GrowthStatusEnum.Stopped; step++)
        {
            growth.Step();
        }

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        CollectionAssert.AreEqual(new[] { data.RightNear.ID, data.RightMiddle.ID }, data.Origin.Inputs);
        CollectionAssert.AreEqual(new[] { new Point(1, 0), new Point(2, 0) }, growth.ConnectorPoints.Take(2).ToArray());
        Assert.AreEqual(data.RightMiddle.Position, growth.ConnectorPoints.Last());
        Assert.AreEqual(CellTestData.DefaultEnergy - growth.ConnectorPoints.Count, data.Origin.GrowthEnergy);
    }

    [TestMethod]
    public void Step_StoppedGrowthPreservesCompletedState()
    {
        var growth = new CellGrowth(data.Origin, [data.RightNear], [(data.Rule((data.RightNear, 1f)), 1f)]);
        growth.Step();
        growth.Step();
        growth.Step();
        growth.Step();
        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        var points = growth.ConnectorPoints.ToArray();
        var inputs = data.Origin.Inputs.ToArray();
        int energy = data.Origin.GrowthEnergy;
        int nextCell = growth.NextCell;

        growth.Step();
        growth.Step();

        Assert.AreEqual(GrowthStatusEnum.Stopped, growth.Status);
        Assert.AreEqual(energy, data.Origin.GrowthEnergy);
        Assert.AreEqual(nextCell, growth.NextCell);
        CollectionAssert.AreEqual(points, growth.ConnectorPoints);
        CollectionAssert.AreEqual(inputs, data.Origin.Inputs);
    }

    [TestMethod]
    [DataRow(3f, 1f, true)]
    [DataRow(1f, 3f, false)]
    public void Step_CombinesRealDirectionAndDistanceRules(float directionWeight, float distanceWeight, bool expectDiagonal)
    {
        var growth = new CellGrowth(data.Origin, [data.PositiveDiagonal, data.Left],
            [(new ScoreByDirection(1f, 1f), directionWeight), (new ScoreByDistance(), distanceWeight)]);

        growth.Step();

        Assert.AreEqual(expectDiagonal ? data.PositiveDiagonal.ID : data.Left.ID, growth.NextCell);
        Assert.AreEqual(GrowthStatusEnum.Growing, growth.Status);
    }

    [TestMethod]
    public void SeparateDataSets_DoNotShareMutableCellState()
    {
        var otherData = new CellTestData();
        var growth = new CellGrowth(data.Origin, [data.RightNear], [(data.Rule((data.RightNear, 1f)), 1f)]);
        growth.Step();
        growth.Step();
        growth.Step();
        data.Origin.Weights.GetWeight();

        Assert.AreEqual(CellTestData.DefaultEnergy - 2, data.Origin.GrowthEnergy);
        CollectionAssert.AreEqual(new[] { data.RightNear.ID }, data.Origin.Inputs);
        Assert.AreEqual(CellTestData.DefaultEnergy, otherData.Origin.GrowthEnergy);
        Assert.IsEmpty(otherData.Origin.Inputs);
        Assert.AreEqual(0, otherData.Origin.Weights.CurrentIndex);
    }
}
