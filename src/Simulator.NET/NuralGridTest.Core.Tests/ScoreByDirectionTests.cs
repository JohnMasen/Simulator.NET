using NuralGridTest.Core.CellGrowthRules;

namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class ScoreByDirectionTests
{
    private readonly CellTestData data = new();

    [TestMethod]
    [DataRow(-1.01f)]
    [DataRow(1.01f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Constructor_RejectsInvalidXBias(float bias)
    {
        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ScoreByDirection(bias, 0f));

        Assert.AreEqual("xBias", exception.ParamName);
    }

    [TestMethod]
    [DataRow(-1.01f)]
    [DataRow(1.01f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Constructor_RejectsInvalidYBias(float bias)
    {
        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ScoreByDirection(0f, bias));

        Assert.AreEqual("yBias", exception.ParamName);
    }

    [TestMethod]
    [DataRow(1f, 1f, 1f, 0.5f, 0f, 0.5f)]
    [DataRow(1f, -1f, 0.5f, 1f, 0.5f, 0f)]
    [DataRow(-1f, -1f, 0f, 0.5f, 1f, 0.5f)]
    [DataRow(-1f, 1f, 0.5f, 0f, 0.5f, 1f)]
    public void Execute_ExtremeBiasesScoreEachDiagonalAxis(
        float xBias, float yBias, float first, float second, float third, float fourth)
    {
        var rule = new ScoreByDirection(xBias, yBias);

        var actual = rule.Execute(data.Origin, data.DiagonalCandidates).ToArray();

        float[] expected = [first, second, third, fourth];
        CollectionAssert.AreEqual(expected, actual.Select(item => item.Weight).ToArray());
        CollectionAssert.AreEqual(data.DiagonalCandidates.Select(item => item.ID).ToArray(), actual.Select(item => item.CellID).ToArray());
    }

    [TestMethod]
    [DataRow(1f, 0.5f, 0f)]
    [DataRow(-1f, 0f, 0.5f)]
    public void Execute_XBiasEndpointsDeterministicallyScoreHorizontalCandidates(float bias, float right, float left)
    {
        var rule = new ScoreByDirection(bias, 0f);

        var actual = rule.Execute(data.Origin, [data.RightNear, data.Left]).ToArray();

        Assert.AreEqual(right, actual[0].Weight);
        Assert.AreEqual(left, actual[1].Weight);
    }

    [TestMethod]
    [DataRow(1f, 0.5f, 0f)]
    [DataRow(-1f, 0f, 0.5f)]
    public void Execute_YBiasEndpointsDeterministicallyScoreVerticalCandidates(float bias, float positive, float negative)
    {
        var rule = new ScoreByDirection(0f, bias);

        var actual = rule.Execute(data.Origin, [data.PositiveY, data.NegativeY]).ToArray();

        Assert.AreEqual(positive, actual[0].Weight);
        Assert.AreEqual(negative, actual[1].Weight);
    }

    [TestMethod]
    [DataRow(-1f, -1f)]
    [DataRow(0f, 0f)]
    [DataRow(0.6f, -0.3f)]
    [DataRow(1f, 1f)]
    public void Execute_OverlappingPositionNeverMatchesEitherDirection(float xBias, float yBias)
    {
        var rule = new ScoreByDirection(xBias, yBias);

        var actual = rule.Execute(data.Origin, [data.Overlapping]).Single();

        Assert.AreEqual(data.Overlapping.ID, actual.CellID);
        Assert.AreEqual(0f, actual.Weight);
    }

    [TestMethod]
    public void Execute_DirectionScoreDoesNotDependOnDistance()
    {
        var rule = new ScoreByDirection(1f, 1f);

        var actual = rule.Execute(data.Origin, data.DistanceCandidates).ToArray();

        CollectionAssert.AreEqual(new[] { 0.5f, 0.5f, 0.5f }, actual.Select(item => item.Weight).ToArray());
    }

    [TestMethod]
    public void Execute_HandlesExtremeCoordinatesWithoutSubtractingThem()
    {
        var rule = new ScoreByDirection(1f, 1f);

        var actual = rule.Execute(data.NegativeExtreme, [data.PositiveExtreme, data.Origin]).ToArray();
        var reverse = rule.Execute(data.PositiveExtreme, [data.NegativeExtreme]).Single();

        CollectionAssert.AreEqual(new[] { 1f, 1f }, actual.Select(item => item.Weight).ToArray());
        Assert.AreEqual(0f, reverse.Weight);
    }

    [TestMethod]
    [DataRow(0f, 0f)]
    [DataRow(0.6f, -0.4f)]
    public void Execute_RandomScoresStayDiscreteAndPreserveCandidateIdentity(float xBias, float yBias)
    {
        var candidates = data.AxisCandidates.Concat(data.DiagonalCandidates).ToArray();
        var rule = new ScoreByDirection(xBias, yBias);

        var actual = rule.Execute(data.Origin, candidates).ToArray();

        CollectionAssert.AreEqual(candidates.Select(item => item.ID).ToArray(), actual.Select(item => item.CellID).ToArray());
        foreach (var item in actual)
        {
            Assert.IsTrue(item.Weight is 0f or 0.5f or 1f);
        }
        foreach (var item in actual.Take(data.AxisCandidates.Length))
        {
            Assert.IsTrue(item.Weight is 0f or 0.5f);
        }
    }

    [TestMethod]
    public void Execute_EmptyCandidatesReturnEmptyScores()
    {
        var rule = new ScoreByDirection(0f, 0f);

        Assert.IsEmpty(rule.Execute(data.Origin, []));
    }

    [TestMethod]
    public void Execute_RejectsNullCurrentCell()
    {
        var rule = new ScoreByDirection(0f, 0f);

        var exception = Assert.ThrowsExactly<ArgumentNullException>(() => rule.Execute(null!, data.AxisCandidates));

        Assert.AreEqual("currentCell", exception.ParamName);
    }

    [TestMethod]
    public void Execute_RejectsNullCandidates()
    {
        var rule = new ScoreByDirection(0f, 0f);

        var exception = Assert.ThrowsExactly<ArgumentNullException>(() => rule.Execute(data.Origin, null!));

        Assert.AreEqual("candidates", exception.ParamName);
    }
}
