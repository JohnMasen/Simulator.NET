using NuralGridTest.Core.CellActivators;

namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class SignalNetworkSimulationTests
{
    private readonly CellTestData data = new();

    [TestMethod]
    public void Step_UsesWeightedPreviousFrameAndIndependentStates()
    {
        var grid = new CellGrid(5, 1);
        grid.InputCells.Add(data.Origin);
        grid.ProcessingCells.Add(data.RightNear);
        grid.OutputCells.Add(data.RightMiddle);
        Connect(data.RightNear, data.Origin, 1f);
        Connect(data.RightMiddle, data.RightNear, 1f);
        var activator = new TimedCellActivator();
        var sim = new SignalNetworkSimulation(grid, new Dictionary<int, double> { [data.Origin.ID] = 1 }, 3, activator);

        Assert.AreEqual(1f, sim.Outputs[data.Origin.ID]);
        Assert.AreEqual(0f, sim.Outputs[data.RightNear.ID]);
        sim.Step();
        Assert.AreEqual(TimedActivationState.Rising, sim.GetActivationContext(data.RightNear.ID)!.State);
        Assert.AreEqual(TimedActivationState.Idle, sim.GetActivationContext(data.RightMiddle.ID)!.State);
        Assert.AreEqual(0f, sim.Outputs[data.RightMiddle.ID]);
        Assert.AreEqual(TimedActivationState.Idle, activator.State);
        sim.Step();
        Assert.AreEqual(1f, sim.Outputs[data.Origin.ID]);
        Assert.AreEqual(0f, sim.Outputs[data.RightMiddle.ID]);
        sim.Step();
        Assert.AreEqual(0f, sim.Outputs[data.Origin.ID]);
        Assert.IsTrue(sim.Outputs[data.RightMiddle.ID] > 0);
        Assert.AreEqual(TimedActivationState.Rising, sim.GetActivationContext(data.RightMiddle.ID)!.State);
        Assert.AreEqual(TimedActivationState.Falling, sim.GetActivationContext(data.RightNear.ID)!.State);
    }

    [TestMethod]
    public void Step_UsesSignedWeightsAndInputDuration()
    {
        var grid = new CellGrid(5, 1);
        grid.InputCells.Add(data.Origin);
        grid.InputCells.Add(data.Left);
        grid.OutputCells.Add(data.RightMiddle);
        Connect(data.RightMiddle, data.Origin, 1f);
        Connect(data.RightMiddle, data.Left, -1f);
        var sim = new SignalNetworkSimulation(grid, new Dictionary<int, double>
        {
            [data.Origin.ID] = 1,
            [data.Left.ID] = 0.5
        }, 4, new TimedCellActivator());
        for (int i = 0; i < 4; i++) sim.Step();
        Assert.AreEqual(TimedActivationState.Idle, sim.GetActivationContext(data.RightMiddle.ID)!.State);
        Assert.AreEqual(0f, sim.Outputs[data.Origin.ID]);
        Assert.AreEqual(0f, sim.Outputs[data.Left.ID]);
        Assert.IsFalse(sim.CanStep);
        Assert.IsFalse(sim.Step());
    }

    [TestMethod]
    public void Step_FeedbackUsesPreviousOutputAndContinuesAfterInputEnds()
    {
        var grid = new CellGrid(5, 1);
        grid.InputCells.Add(data.Origin);
        grid.ProcessingCells.Add(data.RightNear);
        grid.OutputCells.Add(data.RightMiddle);
        Connect(data.RightNear, data.Origin, 1f);
        Connect(data.RightNear, data.RightMiddle, 1f);
        Connect(data.RightMiddle, data.RightNear, 1f);
        var sim = new SignalNetworkSimulation(grid, new Dictionary<int, double> { [data.Origin.ID] = 1 }, 1,
            new TimedCellActivator(activationDelay: 0));
        sim.Step();
        Assert.AreEqual(0f, sim.Outputs[data.Origin.ID]);
        Assert.IsTrue(sim.CanStep);
        Assert.AreEqual(0f, sim.Outputs[data.RightMiddle.ID]);
        sim.Step();
        Assert.IsTrue(sim.Outputs[data.RightMiddle.ID] > 0);
        Assert.IsTrue(sim.CanStep);
    }

    [TestMethod]
    public void Step_InvalidWeightedSumDoesNotAdvanceAnyCell()
    {
        var grid = new CellGrid(5, 1);
        grid.InputCells.Add(data.Origin);
        grid.ProcessingCells.Add(data.RightNear);
        grid.OutputCells.Add(data.RightMiddle);
        Connect(data.RightNear, data.Origin, 1f);
        Connect(data.RightMiddle, data.Origin, float.MaxValue);
        var sim = new SignalNetworkSimulation(grid, new Dictionary<int, double> { [data.Origin.ID] = 2 }, 1, new TimedCellActivator());
        Assert.ThrowsExactly<InvalidOperationException>(() => sim.Step());
        Assert.AreEqual(0, sim.Frame);
        Assert.AreEqual(0f, sim.Outputs[data.RightNear.ID]);
        Assert.AreEqual(TimedActivationState.Idle, sim.GetActivationContext(data.RightNear.ID)!.State);
    }

    [TestMethod]
    public void Constructor_RejectsInvalidGraphAndInput()
    {
        var grid = new CellGrid(5, 1);
        grid.InputCells.Add(data.Origin);
        grid.OutputCells.Add(data.RightMiddle);
        data.RightMiddle.Inputs.Add(data.Origin.ID);
        var values = new Dictionary<int, double> { [data.Origin.ID] = 1 };
        Assert.ThrowsExactly<ArgumentException>(() => new SignalNetworkSimulation(grid, values, 1, new TimedCellActivator()));
        data.RightMiddle.InputWeights.Add(1);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SignalNetworkSimulation(grid, values, 0, new TimedCellActivator()));
        values[data.Origin.ID] = double.MaxValue;
        Assert.ThrowsExactly<ArgumentException>(() => new SignalNetworkSimulation(grid, values, 1, new TimedCellActivator()));
        values[data.Origin.ID] = 1;
        data.RightMiddle.Inputs[0] = -1;
        Assert.ThrowsExactly<ArgumentException>(() => new SignalNetworkSimulation(grid, values, 1, new TimedCellActivator()));
        data.RightMiddle.Inputs[0] = data.Origin.ID;
        data.RightMiddle.InputWeights[0] = float.NaN;
        Assert.ThrowsExactly<ArgumentException>(() => new SignalNetworkSimulation(grid, values, 1, new TimedCellActivator()));
    }

    private static void Connect(Cell receiver, Cell source, float weight)
    {
        receiver.Inputs.Add(source.ID);
        receiver.InputWeights.Add(weight);
    }
}
