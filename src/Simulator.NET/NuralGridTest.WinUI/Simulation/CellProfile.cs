namespace NuralGridTest.WinUI.Simulation;

public enum CellRole
{
    Input,
    Processing,
    Output
}

public readonly record struct CellProfile(CellRole Role, float XBias, float YBias)
{
    public void AddToGrid(NuralGridTest.Core.CellGrid grid, NuralGridTest.Core.Cell cell)
    {
        switch (Role)
        {
            case CellRole.Input:
                grid.InputCells.Add(cell);
                break;
            case CellRole.Processing:
                grid.ProcessingCells.Add(cell);
                break;
            case CellRole.Output:
                grid.OutputCells.Add(cell);
                break;
            default:
                throw new InvalidOperationException("Unknown cell role.");
        }
    }
}
