using NuralGridTest.Core;
using NuralGridTest.Core.CellActivators;

namespace NuralGridTest.WinUI.Simulation;

public readonly record struct SignalConnection(int SourceId, int ReceiverId, int Port);

public sealed class InputSignalSimulation
{
    public const float MinimumEnergy = 0.000001f;
    private Dictionary<int, double> inputValues = [];
    private SignalNetworkSimulation? simulation;
    private HashSet<int> inputIds = [];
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
    public bool HasPropagationEnergy => simulation?.CanStep == true;
    public bool CanStep => HasPropagationEnergy;

    public void Inject(CellGrid grid, IReadOnlyDictionary<int, double> values, int durationFrames, TimedCellActivator activator)
    {
        var next = new SignalNetworkSimulation(grid, values, durationFrames, activator);
        var cells = grid.InputCells.Concat(grid.ProcessingCells).Concat(grid.OutputCells).ToArray();
        var nextInputIds = grid.InputCells.Select(cell => cell.ID).ToHashSet();
        var reachable = CellGraph.FindReachableIds(cells, values.Keys, nextInputIds);
        Clear();
        simulation = next;
        inputValues = values.ToDictionary(item => item.Key, item => item.Value);
        inputIds = nextInputIds;
        outputIds.UnionWith(grid.OutputCells.Select(cell => cell.ID));
        reachableNodeIds.UnionWith(reachable);
        UpdateNodes();
    }

    public bool Step(int nodeHighlightFadeFrames = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodeHighlightFadeFrames);
        if (simulation is null || (!CanStep && (nodeHighlightFadeFrames == 0 || !HasNodeHighlights(nodeHighlightFadeFrames))))
            return false;
        if (Frame == int.MaxValue)
            throw new InvalidOperationException("The maximum signal frame count has been reached.");
        var nextConnections = new Dictionary<SignalConnection, float>();
        if (simulation.CanStep)
        {
            foreach (var edge in simulation.Connections)
            {
                if (inputIds.Contains(edge.ReceiverId)) continue;
                double signal = (double)simulation.Outputs[edge.SourceId] * edge.Weight;
                float brightness = (float)Math.Min(1, Math.Abs(signal));
                if (brightness >= MinimumEnergy)
                    nextConnections[new SignalConnection(edge.SourceId, edge.ReceiverId, edge.Port)] = brightness;
            }
            simulation.Step();
        }
        connectionBrightness.Clear();
        foreach (var item in nextConnections) connectionBrightness.Add(item.Key, item.Value);
        everEnergizedConnections.UnionWith(connectionBrightness.Keys);
        Frame++;
        UpdateNodes();
        return true;
    }

    private void UpdateNodes()
    {
        nodeBrightness.Clear();
        outputHighlights.Clear();
        if (simulation is null) return;
        foreach (var item in simulation.Outputs)
        {
            float brightness = Math.Min(1f, Math.Abs(item.Value));
            if (brightness < MinimumEnergy) continue;
            nodeBrightness[item.Key] = brightness;
            if (outputIds.Contains(item.Key)) outputHighlights[item.Key] = brightness;
            lastActivationFrames[item.Key] = Frame;
            everEnergizedNodeIds.Add(item.Key);
        }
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
    public float GetNodeValue(int id) => simulation?.Outputs.GetValueOrDefault(id) ?? 0;
    public TimedCellActivationContext? GetActivationContext(int id) => simulation?.GetActivationContext(id);
    public float GetNodeDisplayBrightness(int id) => outputHighlights.TryGetValue(id, out float value) ? value : GetNodeBrightness(id);
    public float GetConnectionBrightness(int source, int receiver, int port)
        => connectionBrightness.TryGetValue(new SignalConnection(source, receiver, port), out float value) ? value : 0;

    public void Clear()
    {
        inputValues.Clear();
        simulation = null;
        inputIds.Clear();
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
