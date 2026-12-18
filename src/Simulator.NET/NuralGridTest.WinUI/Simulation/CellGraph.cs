using NuralGridTest.Core;

namespace NuralGridTest.WinUI.Simulation;

internal static class CellGraph
{
    public static HashSet<int> FindReachableIds(IEnumerable<Cell> cells, IEnumerable<int> sourceIds, IReadOnlySet<int> inputIds)
    {
        var outgoing = cells.Where(receiver => !inputIds.Contains(receiver.ID))
            .SelectMany(receiver => receiver.Inputs.Select(source => (Source: source, Receiver: receiver.ID)))
            .GroupBy(edge => edge.Source)
            .ToDictionary(group => group.Key, group => group.Select(edge => edge.Receiver).ToArray());
        var reachable = sourceIds.ToHashSet();
        var pending = new Queue<int>(reachable);
        while (pending.TryDequeue(out int source))
        {
            if (!outgoing.TryGetValue(source, out var receivers)) continue;
            foreach (int receiver in receivers)
                if (reachable.Add(receiver)) pending.Enqueue(receiver);
        }
        return reachable;
    }
}
