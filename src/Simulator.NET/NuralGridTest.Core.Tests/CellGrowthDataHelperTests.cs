namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class CellGrowthDataHelperTests
{
    private readonly CellTestData data = new();

    [TestMethod]
    [DataRow(2f, 4f, 6f, 0f, 0.5f, 1f)]
    [DataRow(-6f, -4f, -2f, 0f, 0.5f, 1f)]
    [DataRow(6f, 2f, 4f, 1f, 0f, 0.5f)]
    public void RMSNorm_UsesMinMaxNormalizationWithoutReordering(
        float first, float second, float third, float expectedFirst, float expectedSecond, float expectedThird)
    {
        var source = data.Scores(first, second, third);

        var actual = source.RMSNorm().ToArray();

        CollectionAssert.AreEqual(data.Scores(expectedFirst, expectedSecond, expectedThird), actual);
    }

    [TestMethod]
    [DataRow(1, 2f, false)]
    [DataRow(3, -2f, false)]
    [DataRow(3, 0f, false)]
    [DataRow(1, 2f, true)]
    [DataRow(3, -2f, true)]
    [DataRow(3, 0f, true)]
    public void RMSNorm_EqualWeightsReceiveNeutralScores(int count, float weight, bool reverse)
    {
        var source = data.Scores(Enumerable.Repeat(weight, count).ToArray());

        var actual = source.RMSNorm(reverse).ToArray();

        CollectionAssert.AreEqual(data.Scores(Enumerable.Repeat(0.5f, count).ToArray()), actual);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RMSNorm_EmptySequenceThrows(bool reverse)
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => Array.Empty<CellGrowthData>().RMSNorm(reverse).ToArray());
    }

    [TestMethod]
    [DataRow(2f, 4f, 6f, 1f, 0.5f, 0f)]
    [DataRow(-6f, -4f, -2f, 1f, 0.5f, 0f)]
    [DataRow(6f, 2f, 4f, 0f, 1f, 0.5f)]
    public void RMSNorm_ReverseUsesMinMaxNormalizationWithoutReordering(
        float first, float second, float third, float expectedFirst, float expectedSecond, float expectedThird)
    {
        var source = data.Scores(first, second, third);

        var actual = source.RMSNorm(reverse: true).ToArray();

        CollectionAssert.AreEqual(data.Scores(expectedFirst, expectedSecond, expectedThird), actual);
    }

    [TestMethod]
    [DataRow(2f, 1f, 2f, 3f)]
    [DataRow(-2f, -1f, -2f, -3f)]
    [DataRow(0.5f, 4f, 8f, 12f)]
    public void DivideWeight_DividesEveryScore(float divisor, float first, float second, float third)
    {
        var source = data.Scores(2f, 4f, 6f);

        var actual = source.DivideWeight(divisor).ToArray();

        CollectionAssert.AreEqual(data.Scores(first, second, third), actual);
    }

    [TestMethod]
    [DataRow(0f, 0f, 0f, 0f)]
    [DataRow(2f, 4f, 8f, 12f)]
    [DataRow(-2f, -4f, -8f, -12f)]
    [DataRow(0.5f, 1f, 2f, 3f)]
    public void MultiplyWeight_MultipliesEveryScore(float multiplier, float first, float second, float third)
    {
        var source = data.Scores(2f, 4f, 6f);

        var actual = source.MultiplyWeight(multiplier).ToArray();

        CollectionAssert.AreEqual(data.Scores(first, second, third), actual);
    }

    [TestMethod]
    public void Transformations_PreserveIDsAndDoNotModifySource()
    {
        var source = data.Scores(0f, 0.5f, 1f);
        var snapshot = source.ToArray();
        var expectedIDs = snapshot.Select(item => item.CellID).ToArray();

        CellGrowthData[][] transformed =
        [
            source.RMSNorm().ToArray(),
            source.RMSNorm(reverse: true).ToArray(),
            source.DivideWeight(2f).ToArray(),
            source.MultiplyWeight(2f).ToArray()
        ];

        foreach (var result in transformed)
        {
            CollectionAssert.AreEqual(expectedIDs, result.Select(item => item.CellID).ToArray());
        }
        CollectionAssert.AreEqual(snapshot, source);
    }

    [TestMethod]
    public void TransformationsOtherThanNormalization_AcceptEmptySequences()
    {
        CellGrowthData[] source = [];

        Assert.IsEmpty(source.DivideWeight(2f));
        Assert.IsEmpty(source.MultiplyWeight(2f));
    }
}
