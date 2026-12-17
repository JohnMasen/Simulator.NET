namespace NuralGridTest.WinUI.Simulation;

public sealed class WeightMatrix
{
    public const int DefaultDimension = 10;
    public const int MaximumDimension = 100;
    private readonly float[] values;

    public WeightMatrix(int rows, int columns, ReadOnlyMemory<float> values)
    {
        ValidateDimension(rows, nameof(rows));
        ValidateDimension(columns, nameof(columns));
        if (values.Length != rows * columns)
        {
            throw new ArgumentException("The number of weights must equal rows times columns.", nameof(values));
        }
        this.values = values.ToArray();
        if (this.values.Any(value => !float.IsFinite(value) || value < 0 || value > 1))
        {
            throw new ArgumentException("Every weight must be a finite number between 0 and 1.", nameof(values));
        }
        Rows = rows;
        Columns = columns;
    }

    public int Rows { get; }
    public int Columns { get; }
    public ReadOnlyMemory<float> Values => values;

    public static WeightMatrix CreateRandom(int rows = DefaultDimension, int columns = DefaultDimension)
    {
        ValidateDimension(rows, nameof(rows));
        ValidateDimension(columns, nameof(columns));
        return new WeightMatrix(rows, columns, Enumerable.Range(0, rows * columns)
            .Select(_ => Random.Shared.NextSingle()).ToArray());
    }

    private static void ValidateDimension(int value, string name)
    {
        if (value < 1 || value > MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(name, $"Matrix dimensions must be between 1 and {MaximumDimension}.");
        }
    }
}
