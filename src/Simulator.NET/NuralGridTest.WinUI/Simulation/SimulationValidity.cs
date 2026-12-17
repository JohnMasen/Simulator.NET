using NuralGridTest.Core;

namespace NuralGridTest.WinUI.Simulation;

public sealed class SimulationValidity
{
    private SimulationValidity(bool isValid, string message)
    {
        IsValid = isValid;
        Details = message;
    }

    public bool IsValid { get; }
    public string Summary => IsValid ? Details : $"Invalid: {Details}";
    public string Details { get; }

    public static SimulationValidity Evaluate(CellGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        bool isValid = grid.Validate(out string message);
        return new SimulationValidity(isValid, message);
    }
}
