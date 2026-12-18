namespace NuralGridTest.Core.CellActivators;

/// <summary>Independent simulation state associated with a shared timed activator.</summary>
public sealed class TimedCellActivationContext
{
    internal TimedCellActivationContext(TimedCellActivator owner, float voltage)
    {
        Owner = owner;
        Voltage = voltage;
    }

    internal TimedCellActivator Owner { get; }
    internal int ThresholdFrames { get; set; }
    public float Voltage { get; internal set; }
    public float Output { get; internal set; }
    public TimedActivationState State { get; internal set; }

    internal TimedCellActivationContext Copy() => new(Owner, Voltage)
    {
        ThresholdFrames = ThresholdFrames,
        Output = Output,
        State = State
    };
}
