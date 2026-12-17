using NuralGridTest.Core.CellGrowthRules;

namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class ScoreByDistanceTests
{
    private readonly CellTestData data = new();
    private readonly ScoreByDistance rule = new();

    [TestMethod]
    public void Execute_NearerCandidatesReceiveHigherScores()
    {
        var actual = rule.Execute(data.Origin, data.DistanceCandidates).ToArray();

        CollectionAssert.AreEqual(new[]
        {
            new CellGrowthData(data.RightNear.ID, 1f),
            new CellGrowthData(data.RightMiddle.ID, 0.5f),
            new CellGrowthData(data.RightFar.ID, 0f)
        }, actual);
    }

    [TestMethod]
    public void Execute_PreservesCandidateOrderRatherThanSortingScores()
    {
        var actual = rule.Execute(data.Origin, [data.RightFar, data.RightNear, data.RightMiddle]).ToArray();

        CollectionAssert.AreEqual(new[]
        {
            new CellGrowthData(data.RightFar.ID, 0f),
            new CellGrowthData(data.RightNear.ID, 1f),
            new CellGrowthData(data.RightMiddle.ID, 0.5f)
        }, actual);
    }

    [TestMethod]
    public void Execute_UsesManhattanRatherThanEuclideanDistance()
    {
        var actual = rule.Execute(data.Origin, [data.RightMiddle, data.PositiveDiagonal]).ToArray();

        CollectionAssert.AreEqual(new[] { 0.5f, 0.5f }, actual.Select(item => item.Weight).ToArray());
    }

    [TestMethod]
    public void Execute_EqualDistancesInDifferentDirectionsReceiveNeutralScores()
    {
        var actual = rule.Execute(data.Origin, data.AxisCandidates).ToArray();

        CollectionAssert.AreEqual(data.AxisCandidates.Select(item => item.ID).ToArray(), actual.Select(item => item.CellID).ToArray());
        CollectionAssert.AreEqual(new[] { 0.5f, 0.5f, 0.5f, 0.5f }, actual.Select(item => item.Weight).ToArray());
    }

    [TestMethod]
    public void Execute_SingleCandidateReceivesNeutralScore()
    {
        var actual = rule.Execute(data.Origin, [data.RightFar]).Single();

        Assert.AreEqual(new CellGrowthData(data.RightFar.ID, 0.5f), actual);
    }

    [TestMethod]
    public void Execute_AllOverlappingCandidatesReceiveNeutralScores()
    {
        var actual = rule.Execute(data.Origin, [data.Origin, data.Overlapping]).ToArray();

        CollectionAssert.AreEqual(new[]
        {
            new CellGrowthData(data.Origin.ID, 0.5f),
            new CellGrowthData(data.Overlapping.ID, 0.5f)
        }, actual);
    }

    [TestMethod]
    public void Execute_OverlappingCandidateIsPreferredWhenOtherDistancesDiffer()
    {
        var actual = rule.Execute(data.Origin, [data.Overlapping, data.RightNear, data.RightFar]).ToArray();

        Assert.AreEqual(1f, actual[0].Weight);
        Assert.AreEqual(0.6666667f, actual[1].Weight, 0.000001f);
        Assert.AreEqual(0f, actual[2].Weight);
    }

    [TestMethod]
    public void Execute_EmptyCandidatesAreAnInvalidOperation()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => rule.Execute(data.Origin, []).ToArray());
    }
}
