namespace Turian.StateMachine.Tests;

/// <summary>The key of the graph's float parameter.</summary>
[TypeId("4d1f0c7a-2b9e-4f63-8c35-a7e0d9b51246")]
sealed class SpeedKey : IParameterKey<float>;

/// <summary>A key no graph reads.</summary>
[TypeId("9a8b7c6d-5e4f-4a3b-9c2d-1e0f9a8b7c6d")]
sealed class UnusedKey : IParameterKey<int>;

/// <summary>
/// Patrol → (Alert) → Chase → (After 2 s) → Attack → (grounded and ammo above 0, after 0.5 s) → Patrol, and from Patrol
/// also (Speed above 5, higher priority) → Attack.
/// </summary>
sealed class Machine : IDisposable
{
    readonly ServiceProvider services;

    public Machine()
    {
        var collection = new ServiceCollection();
        new GraphModule().ConfigureServices(collection);
        new StateMachineModule().ConfigureServices(collection);
        services = collection.BuildServiceProvider();
        Types = services.GetRequiredService<GraphTypes>();
        Speed.Id = TypeRegistry.GetIdOrThrow(typeof(SpeedKey));
        Asset.Dependencies = [Alert, Speed, Grounded, Ammo];
        foreach (var dependency in services.GetServices<IGraphDependencyRegistrar>())
        {
            foreach (var asset in Asset.Dependencies)
            {
                dependency.Register(asset, Types.Registry);
            }
        }

        Build();
    }

    public GraphTypes Types { get; }

    public GraphAsset Asset { get; } = new();

    public SignalAsset Alert { get; } = new() { DisplayName = "Alert" };

    public FloatParameterAsset Speed { get; } = new() { Default = 1 };

    public BoolParameterAsset Grounded { get; } = new() { Default = true };

    public IntParameterAsset Ammo { get; } = new();

    public ElementId AlertTransition { get; private set; }

    public ElementId Rush { get; private set; }

    public ElementId Calm { get; private set; }

    public ElementId Attack { get; private set; }

    public GraphRunnerComponent Run()
    {
        var node = new Node();
        node.Awake(null, services);
        var runner = new GraphRunnerComponent { Graph = Asset };
        node.AddComponent(runner);
        return runner;
    }

    public void Dispose() => services.Dispose();

    void Build()
    {
        var editor = new GraphEditor(new GraphDocument(Types.Registry, Asset.GraphId));
        var entry = StateGraphBuilder.AddEntry(editor);
        var patrol = State(editor, "Patrol");
        var chase = State(editor, "Chase");
        var attack = State(editor, "Attack");
        Attack = attack.NodeId;
        StateGraphBuilder.Start(editor, entry, patrol.Enter);
        AlertTransition = StateGraphBuilder.AddTransition(editor, patrol.Exit, chase.Enter, Alert.Signal);
        Add(editor, StateMachineNodes.After, new TransitionDelay(2), chase, attack);
        Rush = Add(editor, StateMachineNodes.Condition,
            new TransitionConditions(0, [new(Speed.Id, ParameterComparison.Greater, 5)]), patrol, attack);
        Assert.True(editor.Execute(new SetAnnotationCommand(Rush, StateNodes.Priority.Id, 1)).Succeeded);
        Calm = Add(editor, StateMachineNodes.Condition, new TransitionConditions(0.5, [
            new(Grounded.Id, ParameterComparison.Equal, 1),
            new(Ammo.Id, ParameterComparison.Greater, 0),
        ]), attack, patrol);
        Asset.Save(editor.Document);
    }

    static StateHandle State(GraphEditor editor, string name)
    {
        var state = StateGraphBuilder.AddState(editor, StateMachineNodes.State);
        Assert.True(editor.Execute(new SetPayloadCommand(state.NodeId, new StateName(name))).Succeeded);
        return state;
    }

    static ElementId Add(GraphEditor editor, NodeType type, object payload, StateHandle from, StateHandle to)
    {
        var node = new AddNodeCommand(type, payload);
        Assert.True(editor.Execute(new CompositeCommand("Add transition",
        [
            node, new ConnectCommand(from.Exit.Id, node.PortId(StateNodes.FromKey)),
            new ConnectCommand(node.PortId(StateNodes.ToKey), to.Enter.Id),
        ])).Succeeded);
        return node.NodeId;
    }
}
