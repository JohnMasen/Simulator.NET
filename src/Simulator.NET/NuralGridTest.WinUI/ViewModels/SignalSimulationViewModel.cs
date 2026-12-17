using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NuralGridTest.WinUI.Simulation;

namespace NuralGridTest.WinUI.ViewModels;

public sealed class SignalSimulationViewModel : ObservableObject
{
    private readonly ReplayViewModel inspection;
    private bool isRunning;
    private double signalDecayPercent = 20;
    private double nodeBaseBrightnessPercent = 5;
    private bool boostWeakSignals = true;
    private double connectionWidth = 3;
    private double pointRadius = 2;
    private double stepsPerSecond = 10;
    private int diagramIndex;
    private int displayModeIndex;
    private double nodeHighlightFadeFrames = 10;
    private int renderVersion;
    private string signalError = string.Empty;
    private string nodeHighlightError = string.Empty;
    private IReadOnlyList<CellPropertyViewModel> selectedProperties = [];
    private IReadOnlyList<CellConnectionViewModel> selectedInputPorts = [];
    private IReadOnlyList<CellConnectionViewModel> selectedOutgoingConnections = [];

    public SignalSimulationViewModel(SimulationResultViewModel result)
    {
        inspection = new ReplayViewModel(result);
        inspection.EndCommand.Execute(null);
        var outgoingCounts = Simulation.Cells.SelectMany(cell => cell.Inputs)
            .GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());
        foreach (var cell in Simulation.Grid.InputCells)
            SignalInputs.Add(new SignalInputViewModel(cell.ID, SignalInputs.Count == 0, outgoingCounts.GetValueOrDefault(cell.ID)));
        InjectSignalCommand = new RelayCommand(InjectSignals, () => SignalInputs.Count > 0);
        ToggleSignalRunningCommand = new RelayCommand(() => IsRunning = !IsRunning, () => IsRunning || CanAdvanceSignal);
        StepSignalCommand = new RelayCommand(AdvanceSignal, () => !IsRunning && CanAdvanceSignal);
        ClearSignalCommand = new RelayCommand(ClearSignals, () => Signals.HasInjection);
        RefreshSignals();
    }

    public SimulationResultViewModel Result => inspection.Result;
    public SimulationReplay Simulation => inspection.Simulation;
    public InputSignalSimulation Signals { get; } = new();
    public ObservableCollection<SignalInputViewModel> SignalInputs { get; } = [];
    public ObservableCollection<CellViewModel> Cells => inspection.Cells;
    public IRelayCommand InjectSignalCommand { get; }
    public IRelayCommand ToggleSignalRunningCommand { get; }
    public IRelayCommand StepSignalCommand { get; }
    public IRelayCommand ClearSignalCommand { get; }
    public IReadOnlyList<CellPropertyViewModel> SelectedProperties { get => selectedProperties; private set => SetProperty(ref selectedProperties, value); }
    public IReadOnlyList<CellConnectionViewModel> SelectedInputPorts { get => selectedInputPorts; private set => SetProperty(ref selectedInputPorts, value); }
    public IReadOnlyList<CellConnectionViewModel> SelectedOutgoingConnections { get => selectedOutgoingConnections; private set => SetProperty(ref selectedOutgoingConnections, value); }
    public IReadOnlyList<WeightMatrixRowViewModel> SelectedWeightRows => inspection.SelectedWeightRows;
    public IReadOnlyList<string> SelectedWeightHeaders => inspection.SelectedWeightHeaders;
    public bool HasSelectedCell => SelectedCell is not null;
    public bool NoSelectedCell => !HasSelectedCell;
    public CellViewModel? SelectedCell
    {
        get => inspection.SelectedCell;
        set
        {
            if (inspection.SelectedCell == value) return;
            inspection.SelectedCell = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelectedCell));
            OnPropertyChanged(nameof(NoSelectedCell));
            OnPropertyChanged(nameof(SelectedWeightRows));
            OnPropertyChanged(nameof(SelectedWeightHeaders));
            RefreshSignals();
        }
    }
    public bool IsRunning
    {
        get => isRunning;
        private set
        {
            if (SetProperty(ref isRunning, value))
            {
                OnPropertyChanged(nameof(SignalRunButtonText));
                OnPropertyChanged(nameof(SignalSummary));
                NotifyCommands();
            }
        }
    }
    public string SignalRunButtonText => IsRunning ? "Pause signal" : "Play signal";
    public string TopologySummary => $"Final growth frame {Simulation.Steps}/{Simulation.TotalSteps} | Cells {Cells.Count} | Connections {Simulation.ConnectionCount}";
    public string SignalInputHint => SignalInputs.Count == 0 ? "This recording has no input nodes."
        : $"This final network has {SignalInputs.Count} input nodes. Select one or more below; scroll to see all inputs. Numbers are labels only; selected inputs start at 100% visual energy.";
    public string SignalSummary => !Signals.HasInjection ? "No input injected."
        : $"Signal frame {Signals.Frame} | Propagating nodes {Signals.NodeBrightness.Count} | Active ports {Signals.ConnectionBrightness.Count} | Output highlights {Signals.OutputHighlights.Count}"
        + (IsRunning ? " | Playing" : !CanAdvanceSignal ? " | Energy exhausted"
            : UseNodeHighlights && !Signals.HasPropagationEnergy ? " | Node highlights fading"
            : Signals.Frame == 0 ? " | Injected - step or play to transmit" : " | Paused");
    private IEnumerable<int> DownstreamIds => Simulation.Grid.ProcessingCells.Concat(Simulation.Grid.OutputCells).Select(cell => cell.ID);
    private int ReachableDownstreamCount => DownstreamIds.Count(Signals.ReachableNodeIds.Contains);
    private int EnergizedDownstreamCount => DownstreamIds.Count(Signals.EverEnergizedNodeIds.Contains);
    public string PropagationSummary => !Signals.HasInjection ? "Inject inputs to inspect directed reachability and actual delivery."
        : $"Reachable downstream nodes {ReachableDownstreamCount}/{DownstreamIds.Count()}"
        + $" | Ever energized {EnergizedDownstreamCount}/{ReachableDownstreamCount}"
        + $" | Ever active ports {Signals.EverEnergizedConnections.Count}"
        + $" | Reachable outputs {Simulation.Grid.OutputCells.Count(cell => Signals.ReachableNodeIds.Contains(cell.ID))}/{Simulation.Grid.OutputCells.Count}";
    public string PropagationWarning
    {
        get
        {
            if (!Signals.HasInjection) return string.Empty;
            List<string> messages = [];
            var isolated = SignalInputs.Where(input => Signals.InputValues.ContainsKey(input.CellId) && input.OutgoingConnectionCount == 0)
                .Select(input => $"#{input.CellId}").ToArray();
            if (isolated.Length > 0)
                messages.Add($"Injected inputs with no outgoing connections: {string.Join(", ", isolated)}.");
            int unreachable = DownstreamIds.Count() - ReachableDownstreamCount;
            if (unreachable > 0)
                messages.Add($"{unreachable} processing/output nodes have no directed path from the injected inputs and will stay dark.");
            int neverEnergized = ReachableDownstreamCount - EnergizedDownstreamCount;
            if (!Signals.CanStep && neverEnergized > 0)
                messages.Add($"Energy exhausted before {neverEnergized} reachable nodes reached the energy cutoff. Dark input ports count as zero in the average.");
            return string.Join(" ", messages);
        }
    }
    public bool HasPropagationWarning => PropagationWarning.Length > 0;
    public string SelectionSummary => SelectedCell is not { } selected ? "Select a node to inspect its energy, weights and ports."
        : $"Cell #{selected.Id} | {selected.RoleText} at {selected.PositionText} | Display intensity {GetNodeDisplayIntensity(selected.Id):P4} | Propagation energy {Signals.GetNodeBrightness(selected.Id):P4}";
    public string SignalError
    {
        get => signalError;
        private set { if (SetProperty(ref signalError, value)) OnPropertyChanged(nameof(HasSignalError)); }
    }
    public bool HasSignalError => SignalError.Length > 0;
    public double SignalDecayPercent
    {
        get => signalDecayPercent;
        set
        {
            if (!double.IsFinite(value) || value < 1 || value > 100) throw new ArgumentOutOfRangeException(nameof(value));
            SetProperty(ref signalDecayPercent, value);
        }
    }
    public double NodeBaseBrightnessPercent
    {
        get => nodeBaseBrightnessPercent;
        set
        {
            if (!double.IsFinite(value) || value < 0 || value > 100) throw new ArgumentOutOfRangeException(nameof(value));
            if (SetProperty(ref nodeBaseBrightnessPercent, value)) InvalidateDrawing();
        }
    }
    public bool BoostWeakSignals
    {
        get => boostWeakSignals;
        set { if (SetProperty(ref boostWeakSignals, value)) InvalidateDrawing(); }
    }
    public double ConnectionWidth
    {
        get => connectionWidth;
        set
        {
            if (!double.IsFinite(value) || value < 0.5 || value > 12) throw new ArgumentOutOfRangeException(nameof(value));
            if (SetProperty(ref connectionWidth, value)) InvalidateDrawing();
        }
    }
    public double PointRadius
    {
        get => pointRadius;
        set
        {
            if (!double.IsFinite(value) || value < 1 || value > 24) throw new ArgumentOutOfRangeException(nameof(value));
            if (SetProperty(ref pointRadius, value)) InvalidateDrawing();
        }
    }
    public double StepsPerSecond
    {
        get => stepsPerSecond;
        set
        {
            if (!double.IsFinite(value) || value < 1 || value > 30) throw new ArgumentOutOfRangeException(nameof(value));
            SetProperty(ref stepsPerSecond, value);
        }
    }
    public int DiagramIndex
    {
        get => diagramIndex;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 0);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1);
            if (SetProperty(ref diagramIndex, value))
            {
                OnPropertyChanged(nameof(UseGridLayout));
                InvalidateDrawing();
            }
        }
    }
    public bool UseGridLayout => DiagramIndex == 0;
    public int DisplayModeIndex
    {
        get => displayModeIndex;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 0);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1);
            if (SetProperty(ref displayModeIndex, value))
            {
                OnPropertyChanged(nameof(UseLineHighlights));
                OnPropertyChanged(nameof(UseNodeHighlights));
                if (!CanAdvanceSignal) Pause();
                RefreshSignals();
            }
        }
    }
    public bool UseLineHighlights => DisplayModeIndex == 0;
    public bool UseNodeHighlights => DisplayModeIndex == 1;
    public string NodeHighlightError
    {
        get => nodeHighlightError;
        private set { if (SetProperty(ref nodeHighlightError, value)) OnPropertyChanged(nameof(HasNodeHighlightError)); }
    }
    public bool HasNodeHighlightError => NodeHighlightError.Length > 0;
    public double NodeHighlightFadeFrames
    {
        get => nodeHighlightFadeFrames;
        set
        {
            if (!double.IsFinite(value) || value < 1 || value > 1000 || value != Math.Truncate(value))
            {
                NodeHighlightError = "Fade duration must be a whole number from 1 to 1000 frames.";
                OnPropertyChanged();
                return;
            }
            NodeHighlightError = string.Empty;
            if (SetProperty(ref nodeHighlightFadeFrames, value))
            {
                if (!CanAdvanceSignal) Pause();
                RefreshSignals();
            }
        }
    }
    private bool CanAdvanceSignal => UseNodeHighlights
        ? Signals.HasPropagationEnergy || Signals.HasNodeHighlights((int)NodeHighlightFadeFrames) : Signals.CanStep;
    public int RenderVersion { get => renderVersion; private set => SetProperty(ref renderVersion, value); }

    public void Tick() { if (IsRunning) AdvanceSignal(); }
    public void Pause() => IsRunning = false;

    private void InjectSignals()
    {
        Pause();
        var selected = SignalInputs.Where(input => input.IsSelected).ToArray();
        if (selected.Length == 0 || selected.Any(input => !double.IsFinite(input.Value)))
        {
            SignalError = selected.Length == 0 ? "Select at least one input node." : "Every selected input must have a finite numeric value.";
            return;
        }
        SignalError = string.Empty;
        Signals.Inject(Simulation.Grid, selected.ToDictionary(input => input.CellId, input => input.Value));
        RefreshSignals();
    }

    private void AdvanceSignal()
    {
        Signals.Step(SignalDecayPercent, UseNodeHighlights ? (int)NodeHighlightFadeFrames : 0);
        if (!CanAdvanceSignal) IsRunning = false;
        RefreshSignals();
    }

    private void ClearSignals()
    {
        Pause();
        Signals.Clear();
        SignalError = string.Empty;
        RefreshSignals();
    }

    private void RefreshSignals()
    {
        foreach (var input in SignalInputs) input.Refresh(Signals.GetNodeBrightness(input.CellId));
        SelectedProperties = SelectedCell is not { } selected ? [] :
        [
            new("Display intensity", GetNodeDisplayIntensity(selected.Id).ToString("P4")),
            new("Propagation energy", Signals.GetNodeBrightness(selected.Id).ToString("P4")),
            new("Visual signal frame", Signals.Frame.ToString()),
            new("Reachable from injected inputs", !Signals.HasInjection ? "Not injected" : Signals.ReachableNodeIds.Contains(selected.Id) ? "Yes" : "No"),
            new("Ever energized", !Signals.HasInjection ? "Not injected" : Signals.EverEnergizedNodeIds.Contains(selected.Id) ? "Yes" : "No"),
            .. inspection.SelectedProperties
        ];
        SelectedInputPorts = inspection.SelectedInputPorts.Select(WithEnergy).ToArray();
        SelectedOutgoingConnections = inspection.SelectedOutgoingConnections.Select(WithEnergy).ToArray();
        OnPropertyChanged(nameof(SignalSummary));
        OnPropertyChanged(nameof(PropagationSummary));
        OnPropertyChanged(nameof(PropagationWarning));
        OnPropertyChanged(nameof(HasPropagationWarning));
        OnPropertyChanged(nameof(SelectionSummary));
        InvalidateDrawing();
        NotifyCommands();
    }

    private float GetNodeDisplayIntensity(int id) => UseNodeHighlights
        ? Signals.GetNodeHighlightBrightness(id, (int)NodeHighlightFadeFrames) : Signals.GetNodeDisplayBrightness(id);

    private CellConnectionViewModel WithEnergy(CellConnectionViewModel connection) => connection with
    {
        Brightness = Signals.GetConnectionBrightness(connection.SourceId, connection.ReceiverId, connection.Port)
    };

    private void InvalidateDrawing() => RenderVersion++;
    private void NotifyCommands()
    {
        InjectSignalCommand.NotifyCanExecuteChanged();
        ToggleSignalRunningCommand.NotifyCanExecuteChanged();
        StepSignalCommand.NotifyCanExecuteChanged();
        ClearSignalCommand.NotifyCanExecuteChanged();
    }
}
