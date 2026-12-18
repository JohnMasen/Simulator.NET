using NuralGridTest.Core.CellActivators;

namespace NuralGridTest.Core;

/// <summary>
/// Synchronous weighted signal simulation over a snapshot of a grid. Input cells are
/// externally driven for the requested number of frames and ignore incoming edges.
/// </summary>
public sealed class SignalNetworkSimulation
{
    public readonly record struct Connection(int SourceId, int ReceiverId, int Port, float Weight);

    private readonly TimedCellActivator activator;
    private readonly Dictionary<int, float> inputs;
    private readonly HashSet<int> inputIds;
    private readonly Dictionary<int, Connection[]> incoming;
    private Dictionary<int, TimedCellActivationContext> contexts;
    private Dictionary<int, float> outputs;
    private readonly int inputFrames;

    public SignalNetworkSimulation(CellGrid grid, IReadOnlyDictionary<int, double> inputs,
        int inputFrames, TimedCellActivator activator)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(activator);
        ArgumentOutOfRangeException.ThrowIfLessThan(inputFrames, 1);
        if (inputs.Count == 0)
            throw new ArgumentException("Select at least one input cell.", nameof(inputs));
        var cells = grid.InputCells.Concat(grid.ProcessingCells).Concat(grid.OutputCells).ToArray();
        var cellsById = cells.ToDictionary(cell => cell.ID);
        inputIds = grid.InputCells.Select(cell => cell.ID).ToHashSet();
        if (inputs.Any(pair => !inputIds.Contains(pair.Key) || !double.IsFinite(pair.Value) ||
            pair.Value < -float.MaxValue || pair.Value > float.MaxValue))
            throw new ArgumentException("Input values must be finite floats for existing input cells.", nameof(inputs));
        this.inputs = inputs.ToDictionary(pair => pair.Key, pair => (float)pair.Value);
        this.inputFrames = inputFrames;
        this.activator = activator;
        incoming = new Dictionary<int, Connection[]>();
        foreach (var cell in cells)
        {
            if (cell.Inputs.Count != cell.InputWeights.Count)
                throw new ArgumentException($"Cell #{cell.ID} has mismatched inputs and weights.", nameof(grid));
            var edges = new Connection[cell.Inputs.Count];
            for (int port = 0; port < edges.Length; port++)
            {
                int source = cell.Inputs[port];
                float weight = cell.InputWeights[port];
                if (!cellsById.ContainsKey(source) || !float.IsFinite(weight))
                    throw new ArgumentException($"Cell #{cell.ID} has an invalid source or weight at port {port + 1}.", nameof(grid));
                edges[port] = new Connection(source, cell.ID, port + 1, weight);
            }
            incoming.Add(cell.ID, edges);
        }
        Connections = Array.AsReadOnly(incoming.Values.SelectMany(edges => edges).ToArray());
        contexts = cells.Where(cell => !inputIds.Contains(cell.ID))
            .ToDictionary(cell => cell.ID, _ => activator.CreateContext());
        outputs = cells.ToDictionary(cell => cell.ID, cell => this.inputs.GetValueOrDefault(cell.ID));
    }

    public IReadOnlyList<Connection> Connections { get; }
    public IReadOnlyDictionary<int, float> Outputs => outputs;
    public int Frame { get; private set; }
    public bool CanStep => Frame < inputFrames || outputs.Values.Any(value => value != 0f) ||
        contexts.Values.Any(context => context.State != TimedActivationState.Idle);

    /// <summary>Advance atomically from the previous frame; errors leave the current frame unchanged.</summary>
    public bool Step()
    {
        if (!CanStep) return false;
        if (Frame == int.MaxValue)
            throw new InvalidOperationException("The maximum signal frame count has been reached.");
        var next = new Dictionary<int, float>(outputs.Count);
        var nextContexts = new Dictionary<int, TimedCellActivationContext>(contexts.Count);
        foreach (var node in incoming)
        {
            int id = node.Key;
            if (inputIds.Contains(id))
            {
                next.Add(id, Frame + 1 < inputFrames ? inputs.GetValueOrDefault(id) : 0f);
                continue;
            }
            double sum = 0;
            foreach (var edge in node.Value)
                sum += (double)outputs[edge.SourceId] * edge.Weight;
            if (!double.IsFinite(sum) || sum < -float.MaxValue || sum > float.MaxValue)
                throw new InvalidOperationException($"Weighted input for cell #{id} is outside the finite float range.");
            var context = contexts[id].Copy();
            next.Add(id, activator.Activate((float)sum, outputs[id], context));
            nextContexts.Add(id, context);
        }
        outputs = next;
        contexts = nextContexts;
        Frame++;
        return true;
    }

    public TimedCellActivationContext? GetActivationContext(int cellId) => contexts.GetValueOrDefault(cellId);
}
