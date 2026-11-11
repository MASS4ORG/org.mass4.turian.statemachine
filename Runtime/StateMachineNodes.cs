namespace Turian.Engine.StateMachine;

/// <summary>The name a state shows in tools and logs.</summary>
/// <param name="Name">The designer-chosen name.</param>
public sealed record StateName(string Name);

/// <summary>How long a timed transition waits in its source state.</summary>
/// <param name="Seconds">Seconds in the source state before the transition fires.</param>
public sealed record TransitionDelay(double Seconds);

/// <summary>
/// The state machine node types: a named state, a timed transition and a condition transition. Signal transitions use
/// the built-in transition with a trigger annotation naming a <see cref="SignalAsset"/>.
/// </summary>
public sealed class StateMachineNodes : IStateModule, IGraphLowering
{
    /// <summary>A state with a name and no behavior of its own.</summary>
    public static NodeType State { get; } = new(Id("d8f37555-cac9-48f7-8de3-bce9ab606633"), "Named State",
        [StateNodes.Enter(), StateNodes.Exit()])
    {
        PayloadSerializer = StateNameSerializer.Instance,
        DefaultPayload = static () => new StateName("State"),
    };

    /// <summary>A transition that fires once the machine has spent its delay in the source state.</summary>
    public static NodeType After { get; } = new(Id("8823365d-1e14-45e1-8a6b-ab8059ddd824"), "After",
        [StateNodes.From(), StateNodes.To()])
    {
        PayloadSerializer = TransitionDelaySerializer.Instance,
        DefaultPayload = static () => new TransitionDelay(1),
    };

    /// <summary>A transition that fires when its parameter conditions hold; it may also wait for a trigger.</summary>
    public static NodeType Condition { get; } = new(Id("3f0c8b6a-91d4-4c57-a0e2-7d5b9e1c4a68"), "Condition",
        [StateNodes.From(), StateNodes.To()])
    {
        PayloadSerializer = TransitionConditionsSerializer.Instance,
        DefaultPayload = static () => new TransitionConditions(0, []),
    };

    /// <summary>
    /// On a transition, the fraction of the source state that must have played; see
    /// <see cref="StateMachineInstance.SetStateProgress"/>.
    /// </summary>
    public static AnnotationType ExitTime { get; } =
        new(Id("6a0d3f7e-52b1-4c89-9a4e-1d7c8b2f5e03"), "Exit time", AnnotationKind.Number);

    /// <inheritdoc />
    public void Register(GraphTypeRegistry registry)
    {
        StateNodes.Register(registry);
        registry.NodeTypes.Register(State);
        registry.NodeTypes.Register(After);
        registry.NodeTypes.Register(Condition);
        registry.Annotations.Register(ExitTime);
    }

    /// <inheritdoc />
    public void ConfigureState(StateSemantics semantics) => semantics
        .AddState(State.Id, NamedState.Instance)
        .AddTransition(After.Id, new ReportedTransition(AfterTransition.Instance))
        .AddTransition(Condition.Id, new ReportedTransition(ConditionTransition.Instance));

    /// <summary>
    /// Compiles built-in transitions as condition transitions without conditions, so that they are reported like the
    /// others, and binds each condition to its parameter asset.
    /// </summary>
    public GraphDocument Lower(GraphDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Nodes.Any(static n => n.TypeId == StateNodes.Transition.Id || n.TypeId == Condition.Id))
        {
            return document;
        }

        var json = JsonNode.Parse(GraphJson.Serialize(document))!;
        var builtIn = StateNodes.Transition.Id.ToString();
        foreach (var node in json["nodes"]!.AsArray())
        {
            if (node!["type"]!.GetValue<string>() == builtIn)
            {
                node["type"] = Condition.Id.ToString();
                node["version"] = Condition.Version;
            }
        }

        var lowered = GraphJson.Deserialize(json.ToJsonString(), document.Registry).Document!;
        var editor = new GraphEditor(lowered);
        foreach (var node in lowered.Nodes.Where(static n => n.TypeId == Condition.Id).ToArray())
        {
            var conditions = node.Payload as TransitionConditions ?? new(0, []);
            editor.Execute(new SetPayloadCommand(node.Id, conditions with
            {
                Bound = [.. conditions.All.Select(c => ParameterRegistrar.Find(document.Registry, c.Parameter))],
            }));
        }

        return lowered;
    }

    static StableId Id(string value) => StableId.Parse(value);

    sealed class NamedState : IStateNode
    {
        public static NamedState Instance { get; } = new();
    }

    sealed class AfterTransition : ITransitionNode
    {
        public static AfterTransition Instance { get; } = new();

        public bool ShouldFire(TransitionContext context) =>
            context.Payload is TransitionDelay delay && context.TimeInState >= delay.Seconds;
    }

    sealed class StateNameSerializer : IValueSerializer
    {
        public static StateNameSerializer Instance { get; } = new();

        public void Write(Utf8JsonWriter writer, object? value) => writer.WriteStringValue(((StateName)value!).Name);

        public object? Read(JsonElement element) => new StateName(element.GetString() ?? "");
    }

    sealed class TransitionDelaySerializer : IValueSerializer
    {
        public static TransitionDelaySerializer Instance { get; } = new();

        public void Write(Utf8JsonWriter writer, object? value) =>
            writer.WriteNumberValue(((TransitionDelay)value!).Seconds);

        public object? Read(JsonElement element) => new TransitionDelay(element.GetDouble());
    }

    sealed class TransitionConditionsSerializer : IValueSerializer
    {
        public static TransitionConditionsSerializer Instance { get; } = new();

        public void Write(Utf8JsonWriter writer, object? value) =>
            JsonSerializer.Serialize(writer, (TransitionConditions)value!, ConditionsJson.Default.TransitionConditions);

        public object? Read(JsonElement element) =>
            element.Deserialize(ConditionsJson.Default.TransitionConditions) is { All: not null } conditions
                ? conditions
                : throw new JsonException("A condition transition needs its list of conditions.");
    }
}

/// <summary>The conditions' JSON contract, generated so that native builds can read it.</summary>
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(TransitionConditions))]
sealed partial class ConditionsJson : JsonSerializerContext;
