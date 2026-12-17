using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NuralGridTest.WinUI.Simulation;
using Windows.UI;

namespace NuralGridTest.WinUI.ViewModels;

public sealed class ReplayViewModel : ObservableObject
{
    private bool isRunning;
    private bool focusSelected;
    private int diagramIndex;
    private bool physicalUseCellColors = true;
    private bool gridUseCellColors = true;
    private Color gridColor = Color.FromArgb(255, 56, 189, 248);
    private double gridOpacity = 1;
    private double gridPointRadius = 2;
    private bool gridShowConnections = true;
    private int renderVersion;
    private double stepsPerSecond = 10;
    private CellViewModel? selectedCell;
    private IReadOnlyList<CellPropertyViewModel> selectedProperties = [];
    private IReadOnlyList<WeightMatrixRowViewModel> selectedWeightRows = [];
    private IReadOnlyList<string> selectedWeightHeaders = [];
    private IReadOnlyList<CellConnectionViewModel> selectedInputPorts = [];
    private IReadOnlyList<CellConnectionViewModel> selectedOutgoingConnections = [];

    public ReplayViewModel(SimulationResultViewModel result)
    {
        Result = result;
        Simulation = new SimulationReplay(result.Recording);
        ToggleRunningCommand = new RelayCommand(() => IsRunning = !IsRunning, () => IsRunning || Simulation.CanStep);
        StepCommand = new RelayCommand(Advance, () => !IsRunning && Simulation.CanStep);
        ResetCommand = new RelayCommand(Reset);
        EndCommand = new RelayCommand(GoToEnd, () => !IsRunning && Simulation.CanStep);
        RebuildCells();
    }

    public SimulationResultViewModel Result { get; }
    public SimulationReplay Simulation { get; }
    public ObservableCollection<CellViewModel> Cells { get; } = [];
    public IReadOnlyList<CellPropertyViewModel> SelectedProperties { get => selectedProperties; private set => SetProperty(ref selectedProperties, value); }
    public IReadOnlyList<WeightMatrixRowViewModel> SelectedWeightRows { get => selectedWeightRows; private set => SetProperty(ref selectedWeightRows, value); }
    public IReadOnlyList<string> SelectedWeightHeaders { get => selectedWeightHeaders; private set => SetProperty(ref selectedWeightHeaders, value); }
    public IReadOnlyList<CellConnectionViewModel> SelectedInputPorts { get => selectedInputPorts; private set => SetProperty(ref selectedInputPorts, value); }
    public IReadOnlyList<CellConnectionViewModel> SelectedOutgoingConnections { get => selectedOutgoingConnections; private set => SetProperty(ref selectedOutgoingConnections, value); }
    public IRelayCommand ToggleRunningCommand { get; }
    public IRelayCommand StepCommand { get; }
    public IRelayCommand ResetCommand { get; }
    public IRelayCommand EndCommand { get; }
    public bool IsRunning
    {
        get => isRunning;
        private set
        {
            if (SetProperty(ref isRunning, value))
            {
                OnPropertyChanged(nameof(RunButtonText));
                NotifyCommands();
                if (!value) Refresh();
            }
        }
    }
    public string RunButtonText => IsRunning ? "Pause" : "Play";
    public double StepsPerSecond
    {
        get => stepsPerSecond;
        set
        {
            if (!double.IsFinite(value) || value < 1 || value > 30)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            SetProperty(ref stepsPerSecond, value);
        }
    }
    public bool FocusSelected
    {
        get => focusSelected;
        set { if (SetProperty(ref focusSelected, value)) InvalidateDrawing(); }
    }
    public int DiagramIndex
    {
        get => diagramIndex;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 0);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 2);
            if (SetProperty(ref diagramIndex, value))
            {
                OnPropertyChanged(nameof(IsPhysicalDiagram));
                OnPropertyChanged(nameof(IsCircularDiagram));
                OnPropertyChanged(nameof(IsGridDiagram));
                OnPropertyChanged(nameof(DiagramDescription));
                InvalidateDrawing();
            }
        }
    }
    public bool IsPhysicalDiagram => DiagramIndex == 0;
    public bool IsCircularDiagram => DiagramIndex == 1;
    public bool IsGridDiagram => DiagramIndex == 2;
    public string DiagramDescription => IsPhysicalDiagram
        ? "Recorded growth sites and tips. No random choices are rerun. +Y is up."
        : "Solid: input -> receiver. Dashed: target -> receiver (weight unassigned). Select a cell to inspect incident weights.";
    public bool PhysicalUseCellColors
    {
        get => physicalUseCellColors;
        set { if (SetProperty(ref physicalUseCellColors, value)) InvalidateDrawing(); }
    }
    public bool GridUseCellColors
    {
        get => gridUseCellColors;
        set
        {
            if (SetProperty(ref gridUseCellColors, value))
            {
                OnPropertyChanged(nameof(GridUsesSingleColor));
                InvalidateDrawing();
            }
        }
    }
    public bool GridUsesSingleColor => !GridUseCellColors;
    public Color GridColor
    {
        get => gridColor;
        set
        {
            value.A = 255;
            if (SetProperty(ref gridColor, value)) InvalidateDrawing();
        }
    }
    public double GridOpacity
    {
        get => gridOpacity;
        set
        {
            if (!double.IsFinite(value) || value < 0 || value > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            if (SetProperty(ref gridOpacity, value)) InvalidateDrawing();
        }
    }
    public double GridPointRadius
    {
        get => gridPointRadius;
        set
        {
            if (!double.IsFinite(value) || value < 1 || value > 24)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            if (SetProperty(ref gridPointRadius, value)) InvalidateDrawing();
        }
    }
    public bool GridShowConnections
    {
        get => gridShowConnections;
        set { if (SetProperty(ref gridShowConnections, value)) InvalidateDrawing(); }
    }
    public int RenderVersion { get => renderVersion; private set => SetProperty(ref renderVersion, value); }
    public int CurrentStep => Simulation.Steps;
    public int TotalSteps => Simulation.TotalSteps;
    public string Summary => $"Step {CurrentStep}/{TotalSteps}  |  Cells {Cells.Count}  |  Active {Simulation.ActiveCellCount}  |  Connections {Simulation.ConnectionCount}";
    public string SelectionSummary => SelectedCell is null ? "Select a cell in a diagram or the table."
        : $"Cell #{SelectedCell.Id} at {SelectedCell.PositionText}  |  {SelectedCell.RoleText}  |  Bias X/Y {SelectedCell.BiasText}"
        + $"  |  {SelectedCell.State}  |  Energy {SelectedCell.Energy}  |  Inputs: {SelectedCell.Inputs}"
        + (Result.Recording.Settings.DirectionWeight == 0 ? "  |  Direction scoring disabled" : string.Empty);
    public bool HasSelectedCell => SelectedCell is not null;
    public bool NoSelectedCell => !HasSelectedCell;
    public CellViewModel? SelectedCell
    {
        get => selectedCell;
        set
        {
            if (SetProperty(ref selectedCell, value))
            {
                OnPropertyChanged(nameof(SelectionSummary));
                OnPropertyChanged(nameof(HasSelectedCell));
                OnPropertyChanged(nameof(NoSelectedCell));
                RefreshSelectedMatrix();
                RefreshSelectedDetails();
                InvalidateDrawing();
            }
        }
    }

    public void Tick()
    {
        if (IsRunning) Advance();
    }

    public void Pause() => IsRunning = false;

    private void Advance()
    {
        Simulation.Step();
        if (IsRunning && !Simulation.CanStep)
        {
            IsRunning = false;
            return;
        }
        Refresh();
    }

    private void Reset()
    {
        IsRunning = false;
        Simulation.Reset();
        RebuildCells();
    }

    private void GoToEnd()
    {
        while (Simulation.CanStep) Simulation.Step();
        Refresh();
    }

    private void RebuildCells()
    {
        int? selectedId = SelectedCell?.Id;
        Cells.Clear();
        foreach (var cell in Simulation.Cells) Cells.Add(new CellViewModel(cell, Simulation.Growths[cell.ID], Simulation.Profiles[cell.ID]));
        SelectedCell = Cells.FirstOrDefault(cell => cell.Id == selectedId);
        Refresh();
    }

    private void Refresh()
    {
        if (!IsRunning)
        {
            foreach (var cell in Cells) cell.Refresh();
            OnPropertyChanged(nameof(SelectionSummary));
            RefreshSelectedDetails();
        }
        OnPropertyChanged(nameof(CurrentStep));
        OnPropertyChanged(nameof(Summary));
        InvalidateDrawing();
        NotifyCommands();
    }

    private void RefreshSelectedMatrix()
    {
        if (SelectedCell is not { } selected)
        {
            SelectedWeightHeaders = [];
            SelectedWeightRows = [];
            return;
        }
        var matrix = selected.Cell.Weights;
        var values = matrix.Weights.ToArray();
        SelectedWeightHeaders = Enumerable.Range(1, matrix.Columns).Select(column => column.ToString()).ToArray();
        SelectedWeightRows = Enumerable.Range(0, matrix.Rows).Select(row => new WeightMatrixRowViewModel((row + 1).ToString(),
            values.Skip(row * matrix.Columns).Take(matrix.Columns).Select(value => value.ToString("G9")).ToArray())).ToArray();
    }

    private void RefreshSelectedDetails()
    {
        if (SelectedCell is not { } selected)
        {
            SelectedProperties = [];
            SelectedInputPorts = [];
            SelectedOutgoingConnections = [];
            return;
        }
        SelectedProperties =
        [
            new("Cell ID", selected.Id.ToString()),
            new("Type", selected.RoleText),
            new("Current output (Value)", selected.CurrentValueText),
            new("Next-frame output (NextValue)", selected.NextValueText),
            new("Core Output field", selected.Cell.Output.ToString("G9")),
            new("Weight matrix", selected.MatrixSize),
            new("Position", selected.PositionText),
            new("Bias X/Y", selected.BiasText),
            new("Energy", selected.Energy.ToString()),
            new("State", selected.State)
        ];
        var connections = new List<CellConnectionViewModel>();
        foreach (var receiver in Simulation.Cells)
        {
            if (receiver.InputWeights.Count != receiver.Inputs.Count)
            {
                throw new InvalidOperationException("Each input port must have exactly one weight.");
            }
            for (int port = 0; port < receiver.Inputs.Count; port++)
            {
                if (receiver.ID == selected.Id || receiver.Inputs[port] == selected.Id)
                {
                    connections.Add(new CellConnectionViewModel(port + 1, receiver.Inputs[port], receiver.ID,
                        port % receiver.Weights.Columns + 1, receiver.InputWeights[port]));
                }
            }
        }
        SelectedInputPorts = connections.Where(connection => connection.ReceiverId == selected.Id).ToArray();
        SelectedOutgoingConnections = connections.Where(connection => connection.SourceId == selected.Id).ToArray();
    }

    private void InvalidateDrawing() => RenderVersion++;
    private void NotifyCommands()
    {
        ToggleRunningCommand.NotifyCanExecuteChanged();
        StepCommand.NotifyCanExecuteChanged();
        EndCommand.NotifyCanExecuteChanged();
    }
}
