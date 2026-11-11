namespace Turian.Engine.StateMachine;

/// <summary>
/// One running machine: an instance of a compiled graph. It is a view that allocates nothing to create, and the default
/// value stands for a stopped machine.
/// </summary>
/// <param name="instances">The compiled graph.</param>
/// <param name="instance">The instance started on it.</param>
public readonly struct StateMachineInstance(GraphInstances instances, InstanceHandle instance)
{
    static readonly ConditionalWeakTable<GraphInstances, Dictionary<Guid, ParameterAsset?>> Used = [];

    /// <summary>Whether the instance is alive.</summary>
    public bool IsRunning => instances?.Buffer.IsAlive(instance) == true;

    /// <summary>The current state node, or null when stopped or the graph has no state machine.</summary>
    public GraphNode? State =>
        IsRunning && instances.Graph is InterpretedGraph { StateMachine: { } machine }
        && machine.TryGetCurrentState(instances.Buffer, instance, out var state)
            ? state
            : null;

    /// <summary>Seconds since the machine entered <see cref="State"/>; 0 on the tick it entered.</summary>
    public double TimeInState =>
        IsRunning && instances.Graph is InterpretedGraph { StateMachine: { } machine }
            ? machine.TimeInState(instances.Buffer, instance)
            : 0;

    /// <summary>
    /// The transition node taken by the latest tick, or null when it changed nothing. Transition types of other modules
    /// are not reported.
    /// </summary>
    public ElementId? FiredTransition =>
        IsRunning && TimeInState <= 0 ? MachineStore.Slot(instances.Buffer, instance).Fired : null;

    /// <summary>Advances the machine by <paramref name="deltaSeconds"/>, taking at most one transition.</summary>
    /// <returns>Whether a transition fired.</returns>
    public bool Update(double deltaSeconds)
    {
        if (!IsRunning)
        {
            return false;
        }

        var slot = MachineStore.Slot(instances.Buffer, instance);
        slot.Fired = null;
        instances.Evaluate(instance, deltaSeconds);
        return slot.Fired is not null;
    }

    /// <summary>
    /// Tells the machine how far through the current state it is, as a fraction of the state's length, before
    /// <see cref="Update"/>. Transitions with an exit time wait for it; it is 0 for hosts that never set it.
    /// </summary>
    public void SetStateProgress(double normalizedTime)
    {
        if (IsRunning)
        {
            MachineStore.Slot(instances.Buffer, instance).Progress = normalizedTime;
        }
    }

    /// <summary>Raises a signal for the next tick; false when stopped or the graph does not use it.</summary>
    public bool Raise(SignalAsset signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        return IsRunning && instances.Graph.Raise(instances.Buffer, instance, new StableId(signal.Id));
    }

    /// <summary>Sets a parameter; false when stopped or no condition of the graph reads it.</summary>
    public bool Set(FloatParameterAsset parameter, float value) => Write(IdOf(parameter), value);

    /// <inheritdoc cref="Set(FloatParameterAsset, float)"/>
    public bool Set(BoolParameterAsset parameter, bool value) => Write(IdOf(parameter), value ? 1 : 0);

    /// <inheritdoc cref="Set(FloatParameterAsset, float)"/>
    public bool Set(IntParameterAsset parameter, int value) => Write(IdOf(parameter), value);

    /// <inheritdoc cref="Set(FloatParameterAsset, float)"/>
    public bool Set<TKey>(float value) where TKey : IParameterKey<float> => Write(ParameterKeyIdentity<TKey>.Id, value);

    /// <inheritdoc cref="Set(FloatParameterAsset, float)"/>
    public bool Set<TKey>(bool value) where TKey : IParameterKey<bool> =>
        Write(ParameterKeyIdentity<TKey>.Id, value ? 1 : 0);

    /// <inheritdoc cref="Set(FloatParameterAsset, float)"/>
    public bool Set<TKey>(int value) where TKey : IParameterKey<int> => Write(ParameterKeyIdentity<TKey>.Id, value);

    /// <summary>The machine's value of a parameter, or the asset's default when it never set it.</summary>
    public float Get(FloatParameterAsset parameter) => (float)Read(IdOf(parameter), parameter.Default);

    /// <inheritdoc cref="Get(FloatParameterAsset)"/>
    public bool Get(BoolParameterAsset parameter) => Read(IdOf(parameter), parameter.Default ? 1 : 0) > 0.5;

    /// <inheritdoc cref="Get(FloatParameterAsset)"/>
    public int Get(IntParameterAsset parameter) => (int)Read(IdOf(parameter), parameter.Default);

    /// <summary>The value of a keyed parameter; the default of an asset the graph does not list is zero.</summary>
    public float GetFloat<TKey>() where TKey : IParameterKey<float> => (float)Read(ParameterKeyIdentity<TKey>.Id);

    /// <inheritdoc cref="GetFloat{TKey}"/>
    public bool GetBool<TKey>() where TKey : IParameterKey<bool> => Read(ParameterKeyIdentity<TKey>.Id) > 0.5;

    /// <inheritdoc cref="GetFloat{TKey}"/>
    public int GetInt<TKey>() where TKey : IParameterKey<int> => (int)Read(ParameterKeyIdentity<TKey>.Id);

    static Guid IdOf(ParameterAsset parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        return parameter.Id;
    }

    bool Write(Guid parameter, double value)
    {
        if (!IsRunning || !Parameters(instances).ContainsKey(parameter))
        {
            return false;
        }

        MachineStore.Slot(instances.Buffer, instance).Values[parameter] = value;
        return true;
    }

    double Read(Guid parameter, double? fallback = null)
    {
        if (!IsRunning)
        {
            return fallback ?? 0;
        }

        return MachineStore.Slot(instances.Buffer, instance).Values.TryGetValue(parameter, out var value)
            ? value
            : fallback ?? Parameters(instances).GetValueOrDefault(parameter)?.DefaultNumber ?? 0;
    }

    // The parameters the graph's conditions and payloads read, collected once per compiled graph.
    static Dictionary<Guid, ParameterAsset?> Parameters(GraphInstances graph)
    {
        if (Used.TryGetValue(graph, out var parameters))
        {
            return parameters;
        }

        parameters = [];
        foreach (var conditions in graph.Document.Nodes.Select(static n => n.Payload).OfType<TransitionConditions>())
        {
            for (var i = 0; i < conditions.All.Count; i++)
            {
                parameters[conditions.All[i].Parameter] = i < conditions.Bound.Length ? conditions.Bound[i] : null;
            }
        }

        foreach (var reader in graph.Document.Nodes.Select(static n => n.Payload).OfType<IParameterPayload>())
        {
            foreach (var id in reader.ParameterIds)
            {
                parameters[id] = ParameterRegistrar.Find(graph.Document.Registry, id);
            }
        }

        Used.AddOrUpdate(graph, parameters);
        return parameters;
    }
}
