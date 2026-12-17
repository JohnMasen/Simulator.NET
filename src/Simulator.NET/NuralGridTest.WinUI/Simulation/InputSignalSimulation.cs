using NuralGridTest.Core;

namespace NuralGridTest.WinUI.Simulation;

public readonly record struct SignalConnection(int SourceId, int ReceiverId, int Port);

public sealed class InputSignalSimulation
{
    public const float MinimumEnergy = 0.000001f;
    private Dictionary<int, double> inputValues = [];
    private Dictionary<int, int[]> incoming = [];
    private SignalConnection[] connections = [];
    private readonly Dictionary<int, float> nodeBrightness = [];
    private readonly Dictionary<SignalConnection, float> connectionBrightness = [];
    private readonly HashSet<int> outputIds = [];
    private readonly Dictionary<int, float> outputHighlights = [];
    private readonly Dictionary<int, int> lastActivationFrames = [];
    private readonly HashSet<int> reachableNodeIds = [];
    private readonly HashSet<int> everEnergizedNodeIds = [];
    private readonly HashSet<SignalConnection> everEnergizedConnections = [];

    public IReadOnlyDictionary<int, double> InputValues => inputValues;
    public IReadOnlyDictionary<int, float> NodeBrightness => nodeBrightness;
    public IReadOnlyDictionary<SignalConnection, float> ConnectionBrightness => connectionBrightness;
    public IReadOnlyDictionary<int, float> OutputHighlights => outputHighlights;
    public IReadOnlySet<int> ReachableNodeIds => reachableNodeIds;
    public IReadOnlySet<int> EverEnergizedNodeIds => everEnergizedNodeIds;
    public IReadOnlySet<SignalConnection> EverEnergizedConnections => everEnergizedConnections;
    public int Frame { get; private set; }
    public bool HasInjection => inputValues.Count > 0;
    public bool HasPropagationEnergy => nodeBrightness.Count > 0 || connectionBrightness.Count > 0;
    public bool CanStep => HasPropagationEnergy || outputHighlights.Count > 0;

    public void Inject(CellGrid grid, IReadOnlyDictionary<int, double> values)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0) throw new ArgumentException("Select at least one input node.", nameof(values));
        var inputs = grid.InputCells.Select(cell => cell.ID).ToHashSet();
        if (values.Any(item => !inputs.Contains(item.Key) || !double.IsFinite(item.Value)))
        {
            throw new ArgumentException("Only existing input nodes with finite numeric values can be injected.", nameof(values));
        }
        var cells = grid.InputCells.Concat(grid.ProcessingCells).Concat(grid.OutputCells).ToDictionary(cell => cell.ID);
        var connections = new List<SignalConnection>();
        foreach (var receiver in cells.Values)
        {
            for (int port = 0; port < receiver.Inputs.Count; port++)
            {
                int source = receiver.Inputs[port];
                if (!cells.ContainsKey(source))
                {
                    throw new ArgumentException($"Cell #{receiver.ID} references missing cell #{source}.", nameof(grid));
                }
                connections.Add(new SignalConnection(source, receiver.ID, port + 1));
            }
        }
        var snapshot = cells.ToDictionary(item => item.Key, item => item.Value.Inputs.ToArray());
        var injectedValues = values.ToDictionary(item => item.Key, item => item.Value);
        Clear();
        inputValues = injectedValues;
        incoming = snapshot;
        this.connections = connections.ToArray();
        outputIds.UnionWith(grid.OutputCells.Select(cell => cell.ID));
        foreach (int id in inputValues.Keys)
        {
            nodeBrightness[id] = 1;
            lastActivationFrames[id] = 0;
        }
        everEnergizedNodeIds.UnionWith(inputValues.Keys);

        // Reachability and history are diagnostics only; neither gates recurrent propagation.
        reachableNodeIds.UnionWith(CellGraph.FindReachableIds(cells.Values, inputValues.Keys));
    }

    public bool Step(double decayPercent, int nodeHighlightFadeFrames = 0)
    {
        if (!double.IsFinite(decayPercent) || decayPercent < 1 || decayPercent > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(decayPercent), "Brightness decay must be between 1 and 100 percent.");
        }
        ArgumentOutOfRangeException.ThrowIfNegative(nodeHighlightFadeFrames);
        if (!CanStep && (nodeHighlightFadeFrames == 0 || !HasNodeHighlights(nodeHighlightFadeFrames))) return false;
        float retention = (float)(1 - decayPercent / 100);
        var next = new Dictionary<int, float>();
        foreach (var node in incoming)
        {
            float energy = node.Value.Length == 0 ? GetNodeBrightness(node.Key)
                : node.Value.Sum(GetNodeBrightness) / node.Value.Length;
            energy *= retention;
            if (energy >= MinimumEnergy) next[node.Key] = energy;
        }
        connectionBrightness.Clear();
        foreach (var connection in connections)
        {
            float energy = GetNodeBrightness(connection.SourceId) * retention;
            if (energy >= MinimumEnergy) connectionBrightness[connection] = energy;
        }
        // Output flashes are display-only so feedback loops cannot amplify propagation energy.
        foreach (int id in outputIds)
        {
            float energy = next.ContainsKey(id) ? 1 : outputHighlights.GetValueOrDefault(id) * retention;
            if (energy >= MinimumEnergy) outputHighlights[id] = energy;
            else outputHighlights.Remove(id);
        }
        nodeBrightness.Clear();
        foreach (var item in next) nodeBrightness[item.Key] = item.Value;
        everEnergizedNodeIds.UnionWith(nodeBrightness.Keys);
        everEnergizedConnections.UnionWith(connectionBrightness.Keys);
        Frame++;
        foreach (int id in nodeBrightness.Keys) lastActivationFrames[id] = Frame;
        return true;
    }

    public bool HasNodeHighlights(int fadeFrames)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(fadeFrames, 1);
        return lastActivationFrames.Values.Any(frame => Frame - frame < fadeFrames);
    }

    public float GetNodeHighlightBrightness(int id, int fadeFrames)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(fadeFrames, 1);
        return lastActivationFrames.TryGetValue(id, out int frame)
            ? Math.Max(0, 1 - (float)(Frame - frame) / fadeFrames) : 0;
    }

    public float GetNodeBrightness(int id) => nodeBrightness.TryGetValue(id, out float value) ? value : 0;
    public float GetNodeDisplayBrightness(int id) => outputHighlights.TryGetValue(id, out float value) ? value : GetNodeBrightness(id);
    public float GetConnectionBrightness(int source, int receiver, int port)
        => connectionBrightness.TryGetValue(new SignalConnection(source, receiver, port), out float value) ? value : 0;

    public void Clear()
    {
        inputValues.Clear();
        incoming.Clear();
        connections = [];
        nodeBrightness.Clear();
        connectionBrightness.Clear();
        outputIds.Clear();
        outputHighlights.Clear();
        lastActivationFrames.Clear();
        reachableNodeIds.Clear();
        everEnergizedNodeIds.Clear();
        everEnergizedConnections.Clear();
        Frame = 0;
    }
}
