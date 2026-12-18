using NuralGridTest.Core.CellActivators;

namespace NuralGridTest.Core.Tests;

[TestClass]
public sealed class TimedCellActivatorTests
{
    [TestMethod]
    public void Activate_RequiresConsecutiveThresholdTicksAndProducesPulse()
    {
        var activator = new TimedCellActivator();
        ICellActivate contract = activator;
        float value = 0;

        value = contract.Activate(0.7f, value);
        value = contract.Activate(0.7f, value);
        Assert.AreEqual(TimedActivationState.Idle, activator.State);
        Assert.AreEqual(0f, value);
        value = contract.Activate(0, value);
        for (int i = 0; i < 2; i++)
            value = contract.Activate(0.7f, value);
        Assert.AreEqual(TimedActivationState.Idle, activator.State);
        value = contract.Activate(0.7f, value);
        Assert.AreEqual(TimedActivationState.Rising, activator.State);
        Assert.AreEqual(0.5f, value, 0.00001f);
        Assert.AreEqual(0.5f, activator.Voltage, 0.00001f);

        value = contract.Activate(-100, value);
        Assert.AreEqual(TimedActivationState.Rising, activator.State);
        Assert.AreEqual(1f, activator.Voltage, 0.00001f);
        value = contract.Activate(0, value);
        Assert.AreEqual(TimedActivationState.Falling, activator.State);
        Assert.AreEqual(1f, value);
        value = contract.Activate(100, value);
        Assert.AreEqual(TimedActivationState.Falling, activator.State);
        Assert.AreEqual(0.7f, activator.Voltage, 0.00001f);
        Assert.IsTrue(value > 0 && value < 1);
        for (int i = 0; i < 10 && activator.State == TimedActivationState.Falling; i++)
            value = contract.Activate(100, value);
        Assert.AreEqual(TimedActivationState.Restoring, activator.State);
        Assert.AreEqual(-0.3f, activator.Voltage, 0.00001f);
        Assert.AreEqual(0f, value);
        for (int i = 0; i < 10 && activator.State == TimedActivationState.Restoring; i++)
            value = contract.Activate(100, value);
        Assert.AreEqual(TimedActivationState.Idle, activator.State);
        Assert.AreEqual(activator.BaseVoltage, activator.Voltage);
        Assert.AreEqual(0f, value);
    }

    [TestMethod]
    public void Activate_HighThresholdAndZeroDelayTriggerImmediately()
    {
        var high = new TimedCellActivator();
        float value = high.Activate(0.9f, 0);
        Assert.AreEqual(TimedActivationState.Rising, high.State);
        Assert.IsTrue(value > 0);

        var delayed = new TimedCellActivator(activationDelay: 0, highThreshold: null);
        delayed.Activate(0.7f, 0);
        Assert.AreEqual(TimedActivationState.Rising, delayed.State);
    }

    [TestMethod]
    public void Reset_ClearsPulseAndThresholdHistory()
    {
        var activator = new TimedCellActivator();
        activator.Activate(0.7f, 0);
        activator.Activate(0.7f, 0);
        activator.Reset();
        activator.Activate(0.7f, 0);
        Assert.AreEqual(TimedActivationState.Idle, activator.State);
        float value = activator.Activate(1, 0);
        Assert.IsTrue(value > 0);
        activator.Reset();
        Assert.AreEqual(TimedActivationState.Idle, activator.State);
        Assert.AreEqual(activator.BaseVoltage, activator.Voltage);
        Assert.AreEqual(0f, activator.Output);
        Assert.ThrowsExactly<ArgumentException>(() => activator.Activate(0, value));
        Assert.AreEqual(0f, activator.Activate(0, 0));
    }

    [TestMethod]
    public void Activate_RejectsInvalidInputsWithoutChangingState()
    {
        var activator = new TimedCellActivator();
        float value = activator.Activate(1, 0);
        float voltage = activator.Voltage;
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => activator.Activate(float.NaN, value));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => activator.Activate(0, float.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentException>(() => activator.Activate(0, 0));
        Assert.AreEqual(TimedActivationState.Rising, activator.State);
        Assert.AreEqual(voltage, activator.Voltage);
        Assert.AreEqual(value, activator.Output);
        Assert.IsTrue(activator.Activate(0, value) >= value);
    }

    [TestMethod]
    public void Activate_SeparateInstancesMaintainIndependentState()
    {
        var first = new TimedCellActivator();
        var second = new TimedCellActivator();
        float firstValue = first.Activate(1, 0);
        Assert.AreEqual(TimedActivationState.Rising, first.State);
        Assert.AreEqual(TimedActivationState.Idle, second.State);
        Assert.AreEqual(0f, second.Activate(0, 0));
        Assert.IsTrue(first.Activate(0, firstValue) >= firstValue);
    }

    [TestMethod]
    public void Activate_SharedInstanceKeepsContextsAndInterfaceStateIndependent()
    {
        var activator = new TimedCellActivator();
        var first = activator.CreateContext();
        var second = activator.CreateContext();
        float firstValue = activator.Activate(1, 0, first);
        Assert.AreEqual(TimedActivationState.Rising, first.State);
        Assert.AreEqual(TimedActivationState.Idle, second.State);
        Assert.AreEqual(TimedActivationState.Idle, activator.State);
        Assert.AreEqual(0f, activator.Activate(0, 0, second));
        Assert.ThrowsExactly<ArgumentException>(() => activator.Activate(0, 0, first));
        Assert.ThrowsExactly<ArgumentException>(() => new TimedCellActivator().Activate(0, 0, first));
        Assert.AreEqual(firstValue, first.Output);
        Assert.IsTrue(activator.Activate(0, firstValue, first) >= firstValue);
        Assert.AreEqual(0f, ((ICellActivate)activator).Activate(0, 0));
    }

    [TestMethod]
    public void ConstructorAndStep_RejectInvalidOrUnrepresentableValues()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new TimedCellActivator(threshold: -0.2f));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TimedCellActivator(highThreshold: 0.1f));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TimedCellActivator(activationDelay: -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TimedCellActivator(risePerTick: 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TimedCellActivator(fallPerTick: float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TimedCellActivator(restorePerTick: -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TimedCellActivator(overDischarge: -1));
        var overflow = new TimedCellActivator(baseVoltage: -float.MaxValue);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => overflow.Activate(-float.MaxValue, 0));
        Assert.AreEqual(TimedActivationState.Idle, overflow.State);
        var tinyStep = new TimedCellActivator(risePerTick: float.Epsilon);
        float value = tinyStep.Activate(1, 0);
        Assert.ThrowsExactly<InvalidOperationException>(() => tinyStep.Activate(0, value));
        Assert.AreEqual(TimedActivationState.Rising, tinyStep.State);
        Assert.AreEqual(value, tinyStep.Output);
    }
}
