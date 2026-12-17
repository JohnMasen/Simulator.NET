using NuralGridTest.Core.CellGrowthRules;

namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class ScoreByRandomTests
{
    private readonly CellTestData data = new();

    [TestMethod]
    public void Execute_ReturnsOneNormalizedScoreForEachCandidate()
    {
        var candidates = data.DistanceCandidates;
        var rule = new ScoreByRandom();

        var scores = rule.Execute(data.Origin, candidates).ToArray();

        CollectionAssert.AreEqual(candidates.Select(cell => cell.ID).ToArray(), scores.Select(score => score.CellID).ToArray());
        foreach (var score in scores)
        {
            Assert.IsTrue(float.IsFinite(score.Weight));
            Assert.IsTrue(score.Weight >= 0f && score.Weight < 1f);
        }
    }

    [TestMethod]
    public void Execute_EmptyCandidatesReturnsNoScores()
    {
        var rule = new ScoreByRandom();

        var scores = rule.Execute(data.Origin, []).ToArray();

        Assert.IsEmpty(scores);
    }
}
