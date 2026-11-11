namespace Turian.Engine.StateMachine;

/// <summary>How a condition compares a parameter with its value; booleans are 1 (true) and 0.</summary>
public enum ParameterComparison
{
    /// <summary>Equal to the value.</summary>
    Equal,

    /// <summary>Different from the value.</summary>
    NotEqual,

    /// <summary>Above the value.</summary>
    Greater,

    /// <summary>At or above the value.</summary>
    GreaterOrEqual,

    /// <summary>Below the value.</summary>
    Less,

    /// <summary>At or below the value.</summary>
    LessOrEqual,
}

/// <summary>One test of a parameter.</summary>
/// <param name="Parameter">The asset id of the parameter.</param>
/// <param name="Comparison">How it is compared.</param>
/// <param name="Value">What it is compared with.</param>
public sealed record ParameterCondition(Guid Parameter, ParameterComparison Comparison, double Value)
{
    const double Tolerance = 1e-6;

    internal bool Holds(double actual) => Comparison switch
    {
        ParameterComparison.Equal => Math.Abs(actual - Value) <= Tolerance,
        ParameterComparison.NotEqual => Math.Abs(actual - Value) > Tolerance,
        ParameterComparison.Greater => actual > Value,
        ParameterComparison.GreaterOrEqual => actual >= Value,
        ParameterComparison.Less => actual < Value,
        ParameterComparison.LessOrEqual => actual <= Value,
        _ => false,
    };
}

/// <summary>What a condition transition needs before it fires: every condition, after a minimum time.</summary>
/// <param name="MinimumTimeInState">Seconds the machine must have spent in the source state.</param>
/// <param name="All">Conditions that must all hold; none means no condition.</param>
public sealed record TransitionConditions(double MinimumTimeInState, IReadOnlyList<ParameterCondition> All)
{
    // The assets behind All, in order; set on the compiled copy of a document only.
    internal ParameterAsset?[] Bound { get; init; } = [];
}

/// <summary>A node payload that reads parameters, so that machines accept values for them.</summary>
public interface IParameterPayload
{
    /// <summary>The asset ids of the parameters read; list the assets in the graph's dependencies.</summary>
    IEnumerable<Guid> ParameterIds { get; }
}

sealed class ConditionTransition : ITransitionNode
{
    public static ConditionTransition Instance { get; } = new();

    public bool ShouldFire(TransitionContext context)
    {
        if (context.Payload is not TransitionConditions conditions
            || context.TimeInState < conditions.MinimumTimeInState)
        {
            return false;
        }

        var slot = MachineStore.Slot(context.Instances, context.Instance);
        for (var i = 0; i < conditions.All.Count; i++)
        {
            var condition = conditions.All[i];
            if (!slot.Values.TryGetValue(condition.Parameter, out var value))
            {
                value = i < conditions.Bound.Length ? conditions.Bound[i]?.DefaultNumber ?? 0 : 0;
            }

            if (!condition.Holds(value))
            {
                return false;
            }
        }

        return true;
    }
}

// Every transition behavior of this brick goes through this, so hosts learn which transition fired.
sealed class ReportedTransition(ITransitionNode behavior) : ITransitionNode
{
    // Hosts add up float frame times, so a state that just ended may read a hair short of 1.
    const double ProgressTolerance = 1e-5;

    public IReadOnlyList<Type> RequiredFeatures => behavior.RequiredFeatures;

    public bool ShouldFire(TransitionContext context)
    {
        var slot = MachineStore.Slot(context.Instances, context.Instance);
        if (context.Node.Annotations.TryGetValue(StateMachineNodes.ExitTime.Id, out var exit) && exit is double at
            && slot.Progress < at - ProgressTolerance)
        {
            return false;
        }

        var fires = behavior.ShouldFire(context);
        if (fires)
        {
            slot.Fired = context.Node.Id;
        }

        return fires;
    }
}

/// <summary>What the graph's own instance buffer does not hold: parameter values and the last transition.</summary>
static class MachineStore
{
    static readonly ConditionalWeakTable<InstanceBuffer, Dictionary<int, MachineSlot>> Buffers = [];

    // Allocates on an instance's first use only; a reused record starts clean.
    internal static MachineSlot Slot(InstanceBuffer buffer, InstanceHandle instance)
    {
        var slots = Buffers.GetOrCreateValue(buffer);
        if (!slots.TryGetValue(instance.Index, out var slot))
        {
            slots.Add(instance.Index, slot = new MachineSlot { Generation = instance.Generation });
        }
        else if (slot.Generation != instance.Generation)
        {
            slot.Generation = instance.Generation;
            slot.Values.Clear();
            slot.Fired = null;
            slot.Progress = 0;
        }

        return slot;
    }
}

sealed class MachineSlot
{
    public int Generation;
    public ElementId? Fired;
    public double Progress;
    public readonly Dictionary<Guid, double> Values = [];
}
