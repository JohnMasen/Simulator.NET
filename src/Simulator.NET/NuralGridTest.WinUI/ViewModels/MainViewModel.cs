using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NuralGridTest.WinUI.Simulation;

namespace NuralGridTest.WinUI.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private double columns = 40;
    private double rows = 30;
    private double cellCount = 20;
    private int maximumCellCount = GridSimulation.GetMaximumCellCount(40, 30);
    private double inputCellCount = 1;
    private double outputCellCount = 1;
    private double growthEnergy = 120;
    private double topN = 3;
    private bool generateUntilValid;
    private double maximumRetries = 10;
    private bool isBusy;
    private bool isFileOperation;
    private string errorMessage = string.Empty;
    private string statusText = "Configure a simulation, then click Run full simulation.";
    private int simulationNumber;
    private WeightMatrix initialWeights = WeightMatrix.CreateRandom();

    public MainViewModel()
    {
        RunSimulationCommand = new AsyncRelayCommand(RunSimulationAsync, () => !IsBusy);
        CancelCommand = new RelayCommand(() => RunSimulationCommand.Cancel(), () => IsBusy && !isFileOperation);
        ClearResultsCommand = new RelayCommand(ClearResults, () => !IsBusy && Results.Count > 0);
        ScoringRules = [DirectionRule, DistanceRule];
    }

    public IAsyncRelayCommand RunSimulationCommand { get; }
    public IRelayCommand CancelCommand { get; }
    public IRelayCommand ClearResultsCommand { get; }
    public ObservableCollection<SimulationResultViewModel> Results { get; } = [];
    public ScoringRuleViewModel DirectionRule { get; } = new(ScoringRuleKind.Direction);
    public ScoringRuleViewModel DistanceRule { get; } = new(ScoringRuleKind.Distance);
    public IReadOnlyList<ScoringRuleViewModel> ScoringRules { get; }
    public double Columns
    {
        get => columns;
        set { if (SetProperty(ref columns, value)) RefreshCellCountLimit(); }
    }
    public double Rows
    {
        get => rows;
        set { if (SetProperty(ref rows, value)) RefreshCellCountLimit(); }
    }
    public double CellCount { get => cellCount; set => SetProperty(ref cellCount, value); }
    public int MaximumCellCount => maximumCellCount;
    public string CellCountHeader => $"Total cells including input/output (1-{MaximumCellCount})";
    public double InputCellCount { get => inputCellCount; set => SetProperty(ref inputCellCount, value); }
    public double OutputCellCount { get => outputCellCount; set => SetProperty(ref outputCellCount, value); }
    public double GrowthEnergy { get => growthEnergy; set => SetProperty(ref growthEnergy, value); }
    public double TopN { get => topN; set => SetProperty(ref topN, value); }
    public bool GenerateUntilValid
    {
        get => generateUntilValid;
        set
        {
            if (SetProperty(ref generateUntilValid, value)) OnPropertyChanged(nameof(CanConfigureRetries));
        }
    }
    public double MaximumRetries { get => maximumRetries; set => SetProperty(ref maximumRetries, value); }
    public bool CanConfigureRetries => CanConfigure && GenerateUntilValid;
    public WeightMatrix InitialWeights => initialWeights;
    public string WeightMatrixSummary => $"Initial weights: {InitialWeights.Rows} x {InitialWeights.Columns}; copied independently to each cell.";

    public void ApplyWeightMatrix(WeightMatrix matrix)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        if (IsBusy) throw new InvalidOperationException("Cannot change the weight matrix during a simulation.");
        initialWeights = matrix;
        OnPropertyChanged(nameof(InitialWeights));
        OnPropertyChanged(nameof(WeightMatrixSummary));
    }
    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (SetProperty(ref isBusy, value))
            {
                OnPropertyChanged(nameof(CanConfigure));
                OnPropertyChanged(nameof(CanConfigureRetries));
                RunSimulationCommand.NotifyCanExecuteChanged();
                CancelCommand.NotifyCanExecuteChanged();
                ClearResultsCommand.NotifyCanExecuteChanged();
            }
        }
    }
    public bool CanConfigure => !IsBusy;
    public string StatusText { get => statusText; private set => SetProperty(ref statusText, value); }
    public string ErrorMessage
    {
        get => errorMessage;
        private set
        {
            if (SetProperty(ref errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public Task SaveGridAsync(SimulationResultViewModel result, string path)
    {
        ArgumentNullException.ThrowIfNull(result);
        return RunGridFileOperationAsync(async () =>
        {
            StatusText = $"Saving {result.Name}...";
            await Task.Run(() => GridArchive.Save(path, result.Recording));
            StatusText = $"Saved {result.Name} to {Path.GetFileName(path)}.";
        });
    }

    public Task LoadGridAsync(string path) => RunGridFileOperationAsync(async () =>
    {
        StatusText = "Loading and validating grid...";
        var recording = await Task.Run(() => GridArchive.Load(path));
        var result = AddResult(recording);
        StatusText = $"Loaded {result.Name} from {Path.GetFileName(path)}. {result.ValiditySummary} Open Replay or Signals to inspect.";
    });

    public void ReportGridFileError(string message)
    {
        ErrorMessage = message;
        StatusText = "Grid file operation failed.";
    }

    private async Task RunGridFileOperationAsync(Func<Task> operation)
    {
        if (IsBusy)
        {
            ReportGridFileError("Wait for the current operation to finish before saving or loading a grid.");
            return;
        }
        isFileOperation = true;
        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            await operation();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or JsonException)
        {
            ReportGridFileError(exception.Message);
        }
        finally
        {
            isFileOperation = false;
            IsBusy = false;
        }
    }

    private SimulationResultViewModel AddResult(SimulationRecording recording)
    {
        var result = new SimulationResultViewModel(++simulationNumber, recording);
        Results.Insert(0, result);
        return result;
    }

    private void RefreshCellCountLimit()
    {
        if (!double.IsFinite(Columns) || Columns != Math.Truncate(Columns) || Columns < 2 || Columns > GridSimulation.MaximumDimension
            || !double.IsFinite(Rows) || Rows != Math.Truncate(Rows) || Rows < 2 || Rows > GridSimulation.MaximumDimension)
        {
            return;
        }
        int maximum = GridSimulation.GetMaximumCellCount((int)Columns, (int)Rows);
        if (SetProperty(ref maximumCellCount, maximum, nameof(MaximumCellCount))) OnPropertyChanged(nameof(CellCountHeader));
        if (CellCount > maximum) CellCount = maximum;
    }

    private GridSimulationSettings? CreateSettings()
    {
        ErrorMessage = string.Empty;
        if (!TryInteger(Columns, 2, GridSimulation.MaximumDimension, "Columns", out int columnCount)
            || !TryInteger(Rows, 2, GridSimulation.MaximumDimension, "Rows", out int rowCount)
            || !TryInteger(CellCount, 1, GridSimulation.GetMaximumCellCount(columnCount, rowCount), "Cell count", out int count)
            || !TryInteger(InputCellCount, 0, Math.Min(count, rowCount), "Input count", out int inputCount)
            || !TryInteger(OutputCellCount, 0, Math.Min(count, rowCount), "Output count", out int outputCount)
            || !TryInteger(GrowthEnergy, 1, GridSimulation.MaximumGrowthEnergy, "Growth energy", out int energy)
            || !TryInteger(TopN, 1, GridSimulation.MaximumTopN, "Top N", out int candidateCount))
        {
            return null;
        }
        int processingCount = count - inputCount - outputCount;
        if (processingCount < 0)
        {
            ErrorMessage = "Input and output counts cannot exceed the total cell count.";
            return null;
        }
        if (processingCount > (columnCount - 2) * rowCount)
        {
            ErrorMessage = "Processing cells must fit the interior columns. Increase the grid or reduce the processing cell count.";
            return null;
        }
        foreach (var rule in ScoringRules.Where(item => item.IsEnabled))
        {
            if (!rule.Validate())
            {
                ErrorMessage = $"{rule.Name}: {rule.ValidationMessage}";
                return null;
            }
        }
        if (!ScoringRules.Any(item => item.IsEnabled && item.Weight > 0))
        {
            ErrorMessage = "Enable at least one scoring rule with a weight greater than zero.";
            return null;
        }
        return new GridSimulationSettings(columnCount, rowCount, count, energy,
            (float)DirectionRule.XBias, (float)DirectionRule.YBias,
            DirectionRule.IsEnabled ? (float)DirectionRule.Weight : 0f,
            DistanceRule.IsEnabled ? (float)DistanceRule.Weight : 0f, candidateCount, inputCount, outputCount, InitialWeights);
    }

    private async Task RunSimulationAsync(CancellationToken cancellationToken)
    {
        var settings = CreateSettings();
        if (settings is null)
        {
            return;
        }
        bool untilValid = GenerateUntilValid;
        int retries = 0;
        if (untilValid && !TryInteger(MaximumRetries, 0, 1000, "Maximum retries", out retries)) return;
        int maximumAttempts = retries + 1;
        int completedAttempts = 0;
        IsBusy = true;
        try
        {
            for (int attempt = 1; attempt <= maximumAttempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                StatusText = untilValid ? $"Generating attempt {attempt}/{maximumAttempts}; growing until all cells are stopped..."
                    : "Running until all cells are stopped...";
                var recording = await Task.Run(() => SimulationRecording.Run(settings, cancellationToken), cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                completedAttempts++;
                if (!untilValid || recording.Validity.IsValid)
                {
                    var result = AddResult(recording);
                    StatusText = $"{result.Name} completed: {result.Elapsed}, {result.Connections} connections. {result.ValiditySummary} "
                        + (untilValid ? $"Found a valid network after {completedAttempts} attempt(s). " : string.Empty)
                        + "Double-click to replay.";
                    break;
                }
                if (attempt == maximumAttempts)
                {
                    ErrorMessage = $"No valid network was generated after {completedAttempts} attempt(s) ({retries} retries). Invalid attempts were not added to the results list.";
                    StatusText = $"Retry limit reached. {recording.Validity.Summary}";
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusText = $"Simulation cancelled after {completedAttempts} completed attempt(s). Previously saved results are retained; no incomplete result was saved.";
        }
        catch (ArgumentException exception)
        {
            ErrorMessage = exception.Message;
            StatusText = "Simulation failed.";
        }
        catch (InvalidOperationException exception)
        {
            ErrorMessage = exception.Message;
            StatusText = "Simulation failed.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ClearResults()
    {
        Results.Clear();
        StatusText = "Results cleared. Configure and run another simulation.";
        ClearResultsCommand.NotifyCanExecuteChanged();
    }

    private bool TryInteger(double value, int minimum, int maximum, string name, out int result)
    {
        if (!double.IsFinite(value) || value != Math.Truncate(value) || value < minimum || value > maximum)
        {
            ErrorMessage = $"{name} must be a whole number between {minimum} and {maximum}.";
            result = 0;
            return false;
        }
        result = (int)value;
        return true;
    }
}
