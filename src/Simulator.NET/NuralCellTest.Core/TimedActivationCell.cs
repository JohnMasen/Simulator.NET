using System;

namespace NuralCellTest.Core
{
    public enum TimedActivationState
    {
        Idle,
        Rising,
        Falling,
        Restoring
    }

    /// <summary>
    /// A time-stepped activation model for one cell. The caller computes the weighted input
    /// and calls <see cref="Step"/> once per simulation tick.
    /// </summary>
    public sealed class TimedActivationCell
    {
        private int thresholdFrames;

        /// <param name="baseVoltage">Resting voltage.</param>
        /// <param name="threshold">Voltage required for delayed activation.</param>
        /// <param name="activationVoltage">Peak voltage reached during activation.</param>
        /// <param name="activationDelay">Consecutive ticks at or above the threshold; zero also activates on the first tick.</param>
        /// <param name="highThreshold">Optional threshold that activates immediately.</param>
        /// <param name="risePerTick">Positive voltage increase per rising tick.</param>
        /// <param name="fallPerTick">Positive voltage decrease per falling tick.</param>
        /// <param name="restorePerTick">Positive voltage increase per restoring tick.</param>
        /// <param name="overDischarge">Distance below resting voltage reached before recovery.</param>
        public TimedActivationCell(
            float baseVoltage = -0.2f,
            float threshold = 0.4f,
            float activationVoltage = 1.2f,
            int activationDelay = 3,
            float? highThreshold = 0.7f,
            float risePerTick = 0.5f,
            float fallPerTick = 0.5f,
            float restorePerTick = 0.1f,
            float overDischarge = 0.1f)
        {
            if (!float.IsFinite(baseVoltage) || !float.IsFinite(threshold) ||
                !float.IsFinite(activationVoltage) || baseVoltage >= threshold || threshold > activationVoltage)
            {
                throw new ArgumentException("Voltages must be finite and satisfy baseVoltage < threshold <= activationVoltage.");
            }
            if (highThreshold is float high &&
                (!float.IsFinite(high) || high < threshold || high > activationVoltage))
            {
                throw new ArgumentOutOfRangeException(nameof(highThreshold), "The high threshold must be between the threshold and peak voltage.");
            }
            ArgumentOutOfRangeException.ThrowIfNegative(activationDelay);
            ValidatePositive(risePerTick, nameof(risePerTick));
            ValidatePositive(fallPerTick, nameof(fallPerTick));
            ValidatePositive(restorePerTick, nameof(restorePerTick));
            if (!float.IsFinite(overDischarge) || overDischarge < 0 ||
                (double)baseVoltage - overDischarge < -float.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(overDischarge));
            }

            BaseVoltage = baseVoltage;
            Threshold = threshold;
            ActivationVoltage = activationVoltage;
            ActivationDelay = activationDelay;
            HighThreshold = highThreshold;
            RisePerTick = risePerTick;
            FallPerTick = fallPerTick;
            RestorePerTick = restorePerTick;
            OverDischarge = overDischarge;
            Voltage = baseVoltage;
        }

        public float BaseVoltage { get; }
        public float Threshold { get; }
        public float ActivationVoltage { get; }
        public int ActivationDelay { get; }
        public float? HighThreshold { get; }
        public float RisePerTick { get; }
        public float FallPerTick { get; }
        public float RestorePerTick { get; }
        public float OverDischarge { get; }
        public float Voltage { get; private set; }
        public TimedActivationState State { get; private set; }

        /// <summary>
        /// Normalized pulse strength in [0, 1]. Idle and recovery do not transmit.
        /// A connection weight may be negative to represent inhibition.
        /// </summary>
        public float Output => State is TimedActivationState.Rising or TimedActivationState.Falling
            ? (float)Math.Clamp(((double)Voltage - BaseVoltage) / ((double)ActivationVoltage - BaseVoltage), 0d, 1d)
            : 0f;

        /// <summary>
        /// Advances one tick. <paramref name="weightedInput"/> is the sum of source outputs
        /// multiplied by connection weights, not a list of raw source outputs. Idle voltage
        /// follows the current input; while active or recovering, input is ignored.
        /// Activation changes state on the triggering tick; voltage rises on the next tick.
        /// </summary>
        public void Step(float weightedInput)
        {
            if (!float.IsFinite(weightedInput))
                throw new ArgumentOutOfRangeException(nameof(weightedInput), "Input must be finite.");

            switch (State)
            {
                case TimedActivationState.Idle:
                    double idleVoltage = (double)BaseVoltage + weightedInput;
                    if (idleVoltage < -float.MaxValue || idleVoltage > float.MaxValue)
                        throw new ArgumentOutOfRangeException(nameof(weightedInput), "Resting voltage plus input must be representable.");
                    Voltage = Math.Min((float)idleVoltage, ActivationVoltage);
                    if (HighThreshold is float high && Voltage >= high)
                    {
                        thresholdFrames = 0;
                        State = TimedActivationState.Rising;
                    }
                    else if (Voltage >= Threshold)
                    {
                        if (thresholdFrames < ActivationDelay)
                            thresholdFrames++;
                        if (thresholdFrames >= ActivationDelay)
                        {
                            thresholdFrames = 0;
                            State = TimedActivationState.Rising;
                        }
                    }
                    else
                    {
                        thresholdFrames = 0;
                    }
                    break;

                case TimedActivationState.Rising:
                    Voltage = MoveTowards(Voltage, ActivationVoltage, RisePerTick);
                    if (Voltage == ActivationVoltage)
                        State = TimedActivationState.Falling;
                    break;

                case TimedActivationState.Falling:
                    float minimum = (float)((double)BaseVoltage - OverDischarge);
                    Voltage = MoveTowards(Voltage, minimum, FallPerTick);
                    if (Voltage == minimum)
                        State = TimedActivationState.Restoring;
                    break;

                case TimedActivationState.Restoring:
                    Voltage = MoveTowards(Voltage, BaseVoltage, RestorePerTick);
                    if (Voltage == BaseVoltage)
                        State = TimedActivationState.Idle;
                    break;

                default:
                    throw new InvalidOperationException("Unknown activation state.");
            }
        }

        /// <summary>Returns the cell to its initial resting state.</summary>
        public void Reset()
        {
            thresholdFrames = 0;
            Voltage = BaseVoltage;
            State = TimedActivationState.Idle;
        }

        private static void ValidatePositive(float value, string name)
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(name, "The step size must be finite and positive.");
        }

        private static float MoveTowards(float current, float target, float amount)
        {
            double distance = (double)target - current;
            if (Math.Abs(distance) <= amount)
                return target;

            float next = (float)(current + Math.CopySign(amount, distance));
            if (next == current)
                throw new InvalidOperationException("The configured step size is too small to change the voltage.");
            return next;
        }
    }
}
