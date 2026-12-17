namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class CellGridTests
{
    private readonly CellTestData data = new();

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
        Assert.AreEqual("Input 1 cannot reach any input cell", message);
    }
}
