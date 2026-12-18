using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NuralGridTest.Core.CellActivators;
using NuralGridTest.WinUI.Simulation;

namespace NuralGridTest.WinUI.ViewModels;

public sealed class SignalSimulationViewModel : ObservableObject
{
    private readonly ReplayViewModel inspection;
    private bool isRunning;
    private double baseVoltage = -0.2;
    private double threshold = 0.4;
    private double activationVoltage = 1.2;
    private double activationDelay = 3;
    private bool useHighThreshold = true;
    private double highThreshold = 0.7;
    private double risePerTick = 0.5;
    private double fallPerTick = 0.5;
    private double restorePerTick = 0.1;
    private double overDischarge = 0.1;
    private double inputDurationFrames = 3;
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
        : $"This final network has {SignalInputs.Count} input nodes. Select one or more below; scroll to see all inputs. Selected values are external inputs, applied for the configured number of frames after restart.";
    public string SignalSummary => !Signals.HasInjection ? "No input injected."
        : $"Signal frame {Signals.Frame} | Lit nodes {Signals.NodeBrightness.Count} | Active ports {Signals.ConnectionBrightness.Count} | Output highlights {Signals.OutputHighlights.Count}"
        + (IsRunning ? " | Playing" : !CanAdvanceSignal ? " | Simulation stopped"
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
                messages.Add($"Simulation stopped before {neverEnergized} reachable nodes produced a visible signal. Reachability does not guarantee activation.");
            return string.Join(" ", messages);
        }
    }
    public bool HasPropagationWarning => PropagationWarning.Length > 0;
    public string SelectionSummary => SelectedCell is not { } selected ? "Select a node to inspect its signal, weights and ports."
        : $"Cell #{selected.Id} | {selected.RoleText} at {selected.PositionText} | Display intensity {GetNodeDisplayIntensity(selected.Id):P4} | Signal intensity {Signals.GetNodeBrightness(selected.Id):P4}";
    public string SignalError
    {
        get => signalError;
        private set { if (SetProperty(ref signalError, value)) OnPropertyChanged(nameof(HasSignalError)); }
    }
    public bool HasSignalError => SignalError.Length > 0;
    public double BaseVoltage { get => baseVoltage; set => SetProperty(ref baseVoltage, value); }
    public double Threshold { get => threshold; set => SetProperty(ref threshold, value); }
    public double ActivationVoltage { get => activationVoltage; set => SetProperty(ref activationVoltage, value); }
    public double ActivationDelay { get => activationDelay; set => SetProperty(ref activationDelay, value); }
    public bool UseHighThreshold { get => useHighThreshold; set => SetProperty(ref useHighThreshold, value); }
    public double HighThreshold { get => highThreshold; set => SetProperty(ref highThreshold, value); }
    public double RisePerTick { get => risePerTick; set => SetProperty(ref risePerTick, value); }
    public double FallPerTick { get => fallPerTick; set => SetProperty(ref fallPerTick, value); }
    public double RestorePerTick { get => restorePerTick; set => SetProperty(ref restorePerTick, value); }
    public double OverDischarge { get => overDischarge; set => SetProperty(ref overDischarge, value); }
    public double InputDurationFrames { get => inputDurationFrames; set => SetProperty(ref inputDurationFrames, value); }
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
    private bool CanAdvanceSignal => Signals.CanStep ||
        (UseNodeHighlights && Signals.HasNodeHighlights((int)NodeHighlightFadeFrames));
    public int RenderVersion { get => renderVersion; private set => SetProperty(ref renderVersion, value); }

    public void Tick() { if (IsRunning) AdvanceSignal(); }
    public void Pause() => IsRunning = false;

    private void InjectSignals()
    {
        Pause();
        try
        {
            var selected = SignalInputs.Where(input => input.IsSelected).ToArray();
            if (selected.Length == 0) throw new ArgumentException("Select at least one input node.");
            if (selected.Any(input => !double.IsFinite(input.Value) || Math.Abs(input.Value) > float.MaxValue))
                throw new ArgumentException("Every selected input must be finite and within the float range.");

            var activator = new TimedCellActivator(
                baseVoltage: ToFloat(BaseVoltage, "Base voltage"),
                threshold: ToFloat(Threshold, "Threshold"),
                activationVoltage: ToFloat(ActivationVoltage, "Peak voltage"),
                activationDelay: ToWholeNumber(ActivationDelay, "Activation delay", 0),
                highThreshold: UseHighThreshold ? ToFloat(HighThreshold, "High threshold") : null,
                risePerTick: ToFloat(RisePerTick, "Rise step"),
                fallPerTick: ToFloat(FallPerTick, "Fall step"),
                restorePerTick: ToFloat(RestorePerTick, "Recovery step"),
                overDischarge: ToFloat(OverDischarge, "Over-discharge"));
            int duration = ToWholeNumber(InputDurationFrames, "Input duration", 1);
            Signals.Inject(Simulation.Grid, selected.ToDictionary(input => input.CellId, input => input.Value), duration, activator);
            SignalError = string.Empty;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ArithmeticException)
        {
            SignalError = ex.Message;
        }
        RefreshSignals();
    }

    private static float ToFloat(double value, string name)
    {
        if (!double.IsFinite(value) || Math.Abs(value) > float.MaxValue)
            throw new ArgumentException($"{name} must be finite and within the float range.");
        return (float)value;
    }

    private static int ToWholeNumber(double value, string name, int minimum)
    {
        if (!double.IsFinite(value) || value < minimum || value > int.MaxValue || value != Math.Truncate(value))
            throw new ArgumentException($"{name} must be a whole number from {minimum} to {int.MaxValue}.");
        return (int)value;
    }

    private void AdvanceSignal()
    {
        try
        {
            Signals.Step(UseNodeHighlights ? (int)NodeHighlightFadeFrames : 0);
            SignalError = string.Empty;
            if (!CanAdvanceSignal) Pause();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or ArithmeticException)
        {
            Pause();
            SignalError = ex.Message;
        }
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
            new("Signal intensity", Signals.GetNodeBrightness(selected.Id).ToString("P4")),
            new("Signal value", Signals.GetNodeValue(selected.Id).ToString("G9")),
            new("Activation state", Signals.GetActivationContext(selected.Id)?.State.ToString() ?? "External input"),
            new("Activation voltage", Signals.GetActivationContext(selected.Id)?.Voltage.ToString("G9") ?? "N/A"),
            new("Signal frame", Signals.Frame.ToString()),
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
