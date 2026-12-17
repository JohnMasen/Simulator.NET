namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class WeightsGridTests
{
    [TestMethod]
    public void Constructor_InitializesDimensionsWeightsAndIndex()
    {
        var weights = CellTestData.WeightValues;

        var grid = new WeightsGrid(weights, 3);

        Assert.AreEqual(2, grid.Rows);
        Assert.AreEqual(3, grid.Columns);
        Assert.AreEqual(0, grid.CurrentIndex);
        CollectionAssert.AreEqual(weights, grid.Weights.ToArray());
    }

    [TestMethod]
    public void Constructor_RejectsEmptyWeights()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => new WeightsGrid(ReadOnlyMemory<float>.Empty, 3));

        Assert.AreEqual("weights", exception.ParamName);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void Constructor_RejectsNonPositiveColumns(int columns)
    {
        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new WeightsGrid(CellTestData.WeightValues, columns));

        Assert.AreEqual("columns", exception.ParamName);
    }

    [TestMethod]
    [DataRow(4)]
    [DataRow(7)]
    public void Constructor_RejectsWeightsNotDivisibleByColumns(int columns)
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(() => new WeightsGrid(CellTestData.WeightValues, columns));

        Assert.AreEqual("weights", exception.ParamName);
    }

    [TestMethod]
    public void GetWeight_SingleRowReturnsColumnsInOrderAndWraps()
    {
        var grid = new WeightsGrid(CellTestData.WeightValues.Take(3).ToArray(), 3);

        var actual = Enumerable.Range(0, 6).Select(_ => grid.GetWeight()).ToArray();

        CollectionAssert.AreEqual(new[] { 1f, 2f, 3f, 1f, 2f, 3f }, actual);
        Assert.AreEqual(0, grid.CurrentIndex);
    }

    [TestMethod]
    public void GetWeight_MultipleRowsOnlySamplesTheCurrentColumn()
    {
        var weights = CellTestData.WeightValues;
        var grid = new WeightsGrid(weights, 3);
        int[] columns = [0, 1, 2, 0, 1, 2, 0, 1, 2];
        int[] nextColumns = [1, 2, 0, 1, 2, 0, 1, 2, 0];

        for (int index = 0; index < columns.Length; index++)
        {
            Assert.AreEqual(columns[index], grid.CurrentIndex);

            float actual = grid.GetWeight();

            Assert.IsTrue(actual == weights[columns[index]] || actual == weights[columns[index] + 3]);
            Assert.AreEqual(nextColumns[index], grid.CurrentIndex);
        }
    }

    [TestMethod]
    public void GetWeight_SingleColumnAlwaysWrapsToZero()
    {
        var weights = CellTestData.WeightValues;
        var grid = new WeightsGrid(weights, 1);

        for (int index = 0; index < 12; index++)
        {
            float actual = grid.GetWeight();

            CollectionAssert.Contains(weights, actual);
            Assert.AreEqual(0, grid.CurrentIndex);
        }
    }
}
