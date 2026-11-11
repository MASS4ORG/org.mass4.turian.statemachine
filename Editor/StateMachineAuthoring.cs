using System.Globalization;

namespace Turian.Editor.StateMachine;

/// <summary>Edits and descriptions of state machine graphs that need no user interface.</summary>
public static class StateMachineAuthoring
{
    /// <summary>
    /// Lists <paramref name="dependency"/> on the graph once, keeping the references that are not resolved yet.
    /// </summary>
    /// <param name="graph">The graph asset.</param>
    /// <param name="dependency">A signal or parameter the graph now refers to.</param>
    /// <param name="load">Finds an asset by id.</param>
    /// <returns>False when a listed asset cannot be loaded, which leaves the list unchanged.</returns>
    public static bool AddDependency(GraphAsset graph, DataAsset dependency, Func<Guid, DataAsset?> load)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(dependency);
        ArgumentNullException.ThrowIfNull(load);

        var listed = new List<DataAsset>(graph.Dependencies.Where(static d => d is not null));
        if (ObjectReferences.TryGetUnresolved(graph, nameof(GraphAsset.Dependencies), out var pending))
        {
            foreach (var id in pending.Where(id => id != Guid.Empty && listed.All(d => d.Id != id)))
            {
                if (load(id) is not { } asset)
                {
                    return false;
                }

                listed.Add(asset);
            }
        }

        if (listed.All(d => d.Id != dependency.Id))
        {
            listed.Add(dependency);
        }

        ObjectReferences.Forget(graph, nameof(GraphAsset.Dependencies));
        graph.Dependencies = listed;
        return true;
    }

    /// <summary>What a node does, in a few words for its card; null for nodes that need none.</summary>
    /// <param name="node">A node of a graph.</param>
    /// <param name="name">The name of an asset.</param>
    public static string? Describe(GraphNode node, Func<Guid, string> name)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(name);

        var parts = new List<string>();
        if (node.Annotations.TryGetValue(StateNodes.Trigger.Id, out var value) && value is StableId trigger)
        {
            parts.Add("on " + name(trigger.Value));
        }

        if (node.Annotations.TryGetValue(StateMachineNodes.ExitTime.Id, out var exit) && exit is double at)
        {
            parts.Add($"exit at {Number(at)}");
        }

        if (node.Payload is TransitionDelay delay)
        {
            parts.Add($"after {Number(delay.Seconds)} s");
        }
        else if (node.Payload is TransitionConditions conditions)
        {
            parts.AddRange(conditions.All.Select(c =>
                $"{name(c.Parameter)} {Symbol(c.Comparison)} {Number(c.Value)}"));
            if (conditions.MinimumTimeInState > 0)
            {
                parts.Add($"min {Number(conditions.MinimumTimeInState)} s");
            }
        }

        return parts.Count > 0 ? string.Join(", ", parts) : null;
    }

    /// <summary>The short form of a comparison.</summary>
    public static string Symbol(ParameterComparison comparison) => comparison switch
    {
        ParameterComparison.Equal => "=",
        ParameterComparison.NotEqual => "!=",
        ParameterComparison.Greater => ">",
        ParameterComparison.GreaterOrEqual => ">=",
        ParameterComparison.Less => "<",
        _ => "<=",
    };

    static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
