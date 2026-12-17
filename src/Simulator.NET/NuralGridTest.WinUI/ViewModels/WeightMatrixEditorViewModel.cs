using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NuralGridTest.WinUI.Simulation;

namespace NuralGridTest.WinUI.ViewModels;

public sealed class WeightMatrixEntryViewModel(int row, int column, double value) : ObservableObject
{
    private double value = value;
    public int Row { get; } = row;
    public int Column { get; } = column;
    public double Value { get => value; set => SetProperty(ref this.value, value); }
}

public sealed class WeightMatrixEditorViewModel : ObservableObject
{
    private double rows;
    private double columns;
    private string validationMessage = string.Empty;
    private IReadOnlyList<WeightMatrixEntryViewModel> entries;

    public WeightMatrixEditorViewModel(WeightMatrix matrix)
    {
        rows = MatrixRows = matrix.Rows;
        columns = MatrixColumns = matrix.Columns;
        var values = matrix.Values.ToArray();
        entries = values.Select((value, index) => new WeightMatrixEntryViewModel(index / MatrixColumns + 1,
            index % MatrixColumns + 1, value)).ToArray();
        ResizeCommand = new RelayCommand(() => Resize(false));
        RandomizeCommand = new RelayCommand(() => Resize(true));
    }

    public double Rows { get => rows; set => SetProperty(ref rows, value); }
    public double Columns { get => columns; set => SetProperty(ref columns, value); }
    public int MatrixRows { get; private set; }
    public int MatrixColumns { get; private set; }
    public IReadOnlyList<WeightMatrixEntryViewModel> Entries { get => entries; private set => SetProperty(ref entries, value); }
    public IRelayCommand ResizeCommand { get; }
    public IRelayCommand RandomizeCommand { get; }
    public string ValidationMessage
    {
        get => validationMessage;
        private set { if (SetProperty(ref validationMessage, value)) OnPropertyChanged(nameof(HasValidationError)); }
    }
    public bool HasValidationError => !string.IsNullOrEmpty(ValidationMessage);

    public WeightMatrix? CreateMatrix()
    {
        if (!Resize(false)) return null;
        foreach (var entry in Entries)
        {
            if (!double.IsFinite(entry.Value) || entry.Value < 0 || entry.Value > 1)
            {
                ValidationMessage = $"Row {entry.Row}, column {entry.Column}: enter a finite number between 0 and 1.";
                return null;
            }
        }
        return new WeightMatrix(MatrixRows, MatrixColumns, Entries.Select(entry => (float)entry.Value).ToArray());
    }

    private bool Resize(bool randomize)
    {
        ValidationMessage = string.Empty;
        if (!double.IsFinite(Rows) || !double.IsFinite(Columns) || Rows != Math.Truncate(Rows) || Columns != Math.Truncate(Columns)
            || Rows < 1 || Rows > WeightMatrix.MaximumDimension || Columns < 1 || Columns > WeightMatrix.MaximumDimension)
        {
            ValidationMessage = $"Rows and columns must be whole numbers between 1 and {WeightMatrix.MaximumDimension}.";
            return false;
        }
        int newRows = (int)Rows;
        int newColumns = (int)Columns;
        if (!randomize && newRows == MatrixRows && newColumns == MatrixColumns) return true;
        var resized = new List<WeightMatrixEntryViewModel>(newRows * newColumns);
        for (int row = 0; row < newRows; row++)
        {
            for (int column = 0; column < newColumns; column++)
            {
                double value = !randomize && row < MatrixRows && column < MatrixColumns
                    ? Entries[row * MatrixColumns + column].Value : Random.Shared.NextSingle();
                resized.Add(new WeightMatrixEntryViewModel(row + 1, column + 1, value));
            }
        }
        MatrixRows = newRows;
        MatrixColumns = newColumns;
        Entries = resized;
        return true;
    }
}
