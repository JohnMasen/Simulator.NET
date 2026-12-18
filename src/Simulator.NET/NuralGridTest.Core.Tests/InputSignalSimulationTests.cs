using NuralGridTest.Core.CellActivators;
using NuralGridTest.WinUI.Simulation;

namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class InputSignalSimulationTests
{
    private readonly CellTestData data = new();

    [TestMethod]
    public void InjectAndStep_DisplaySignedWeightedSignalsAndFadeIndependently()
    {
        var grid = new CellGrid(5, 1);
        grid.InputCells.Add(data.Origin);
        grid.OutputCells.Add(data.RightMiddle);
        data.RightMiddle.Inputs.Add(data.Origin.ID);
        data.RightMiddle.InputWeights.Add(-1);
        var signals = new InputSignalSimulation();
        signals.Inject(grid, new Dictionary<int, double> { [data.Origin.ID] = -2 }, 1, new TimedCellActivator());
        Assert.AreEqual(-2f, signals.GetNodeValue(data.Origin.ID));
        Assert.AreEqual(1f, signals.GetNodeBrightness(data.Origin.ID));
        Assert.AreEqual(1f, signals.GetNodeHighlightBrightness(data.Origin.ID, 3));
        Assert.IsTrue(signals.Step(3));
        Assert.AreEqual(0f, signals.GetNodeValue(data.Origin.ID));
        Assert.AreEqual(1f, signals.GetConnectionBrightness(data.Origin.ID, data.RightMiddle.ID, 1));
        Assert.IsTrue(signals.GetNodeValue(data.RightMiddle.ID) > 0);
        Assert.AreEqual(TimedActivationState.Rising, signals.GetActivationContext(data.RightMiddle.ID)!.State);
        int count = 0;
        while (signals.CanStep && count++ < 20) signals.Step(3);
        Assert.IsFalse(signals.CanStep);
        Assert.IsTrue(signals.EverEnergizedConnections.Contains(new SignalConnection(data.Origin.ID, data.RightMiddle.ID, 1)));
        while (signals.HasNodeHighlights(3) && count++ < 30) signals.Step(3);
        Assert.IsFalse(signals.HasNodeHighlights(3));
        Assert.AreEqual(0f, signals.GetNodeBrightness(data.RightMiddle.ID));
        Assert.IsFalse(signals.Step(3));
    }

    [TestMethod]
    public void InvalidRestart_PreservesExistingSimulationAndClearResetsHistory()
    {
        var grid = new CellGrid(5, 1);
        grid.InputCells.Add(data.Origin);
        grid.OutputCells.Add(data.RightMiddle);
        data.RightMiddle.Inputs.Add(data.Origin.ID);
        data.RightMiddle.InputWeights.Add(1);
        var signals = new InputSignalSimulation();
        var values = new Dictionary<int, double> { [data.Origin.ID] = 1 };
        signals.Inject(grid, values, 3, new TimedCellActivator());
        signals.Step();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => signals.Inject(grid, values, 0, new TimedCellActivator()));
        Assert.AreEqual(1, signals.Frame);
        Assert.IsTrue(signals.HasInjection);
        Assert.IsTrue(signals.Step());
        signals.Clear();
        Assert.AreEqual(0, signals.Frame);
        Assert.IsFalse(signals.HasInjection);
        Assert.IsFalse(signals.CanStep);
        Assert.IsEmpty(signals.EverEnergizedNodeIds);
        Assert.IsEmpty(signals.EverEnergizedConnections);
    }

    [TestMethod]
    public void Reachability_DoesNotTraverseIncomingEdgesOfExternalInputs()
    {
        var grid = new CellGrid(5, 1);
        grid.InputCells.Add(data.Origin);
        grid.InputCells.Add(data.Left);
        grid.OutputCells.Add(data.RightMiddle);
        data.Left.Inputs.Add(data.Origin.ID);
        data.Left.InputWeights.Add(1);
        data.RightMiddle.Inputs.Add(data.Left.ID);
        data.RightMiddle.InputWeights.Add(1);
        var signals = new InputSignalSimulation();
        signals.Inject(grid, new Dictionary<int, double> { [data.Origin.ID] = 1 }, 3, new TimedCellActivator());
        Assert.IsFalse(signals.ReachableNodeIds.Contains(data.Left.ID));
        Assert.IsFalse(signals.ReachableNodeIds.Contains(data.RightMiddle.ID));
        signals.Step();
        Assert.IsEmpty(signals.ConnectionBrightness);
        Assert.AreEqual(0f, signals.GetNodeValue(data.RightMiddle.ID));
    }
}
