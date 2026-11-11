namespace Turian.Editor.StateMachine;

/// <summary>
/// The properties of the selected state or transition of an open graph: its name, delay, signal, priority and
/// conditions. Picking a signal or parameter also lists it in the graph's dependencies.
/// </summary>
/// <param name="workspace">The open tabs.</param>
/// <param name="documentId">The id of the panel's document.</param>
/// <param name="assets">The project's signals and parameters.</param>
public sealed class StateMachinePanel(AssetWorkspace workspace, string documentId, StateMachineAssets assets) : IPanel
{
    /// <summary>The panel's id in the dock layout.</summary>
    public const string PanelId = "turian.statemachine.properties";

    static readonly ParameterComparison[] Comparisons = Enum.GetValues<ParameterComparison>();

    /// <inheritdoc />
    public void Render(Gui gui)
    {
        ArgumentNullException.ThrowIfNull(gui);
        if (workspace.Find(documentId)?.Document is not GraphWorkspaceDocument
            {
                IsDisposed: false, IsReadOnly: false, View: { } view,
            } document)
        {
            return;
        }

        using var panel = gui.Node().Expand().Direction(Axis.Vertical).Gap(6).Padding(6).Enter();
        var selected = view.Canvas.Navigation.SelectedKeys;
        var node = view.Editor.Document.Nodes.FirstOrDefault(n => selected.Contains(n.Id.ToString()));
        var handled = node is not null && StateMachinePanelSections.Draw(gui, document, view, node);
        if (node?.Payload is StateName state)
        {
            DrawName(gui, view, node, state);
        }
        else if (node?.Payload is TransitionDelay delay)
        {
            DrawDelay(gui, view, node, delay);
            DrawSignal(gui, document, view, node);
            DrawExitTime(gui, view, node);
        }
        else if (node?.Payload is TransitionConditions conditions)
        {
            DrawSignal(gui, document, view, node);
            DrawExitTime(gui, view, node);
            DrawConditions(gui, document, view, node, conditions);
        }
        else if (node?.TypeId == StateNodes.Transition.Id)
        {
            DrawSignal(gui, document, view, node);
            DrawExitTime(gui, view, node);
        }
        else if (!handled)
        {
            StateMachinePanelSections.Label(gui, "Select a state or a transition.");
        }
    }

    static void DrawExitTime(Gui gui, GraphDocumentView view, GraphNode node)
    {
        var on = node.Annotations.TryGetValue(StateMachineNodes.ExitTime.Id, out var value) && value is double;
        var at = value is double exit ? exit : 1;
        StateMachinePanelSections.Label(gui, "Wait for exit time");
        if (gui.Checkbox(ref on, id: $"fsm/exit/{node.Id}").Changed)
        {
            view.Execute(new SetAnnotationCommand(node.Id, StateMachineNodes.ExitTime.Id, on ? at : null));
        }

        if (on && gui.NumberField(ref at, 0.05, 0, format: "0.###", id: $"fsm/exit-time/{node.Id}").Changed)
        {
            view.Execute(new SetAnnotationCommand(node.Id, StateMachineNodes.ExitTime.Id, at));
        }
    }

    static void DrawName(Gui gui, GraphDocumentView view, GraphNode node, StateName state)
    {
        StateMachinePanelSections.Label(gui, "Name");
        var name = state.Name;
        if (gui.TextInput(ref name, "State", id: $"fsm/name/{node.Id}").Changed)
        {
            view.Execute(new SetPayloadCommand(node.Id, new StateName(name)));
        }
    }

    static void DrawDelay(Gui gui, GraphDocumentView view, GraphNode node, TransitionDelay delay)
    {
        StateMachinePanelSections.Label(gui, "Seconds");
        var seconds = delay.Seconds;
        if (gui.NumberField(ref seconds, 0.1, 0, id: $"fsm/delay/{node.Id}").Changed)
        {
            view.Execute(new SetPayloadCommand(node.Id, new TransitionDelay(seconds)));
        }
    }

    // The trigger and priority annotations every transition has.
    void DrawSignal(Gui gui, GraphWorkspaceDocument document, GraphDocumentView view, GraphNode node)
    {
        var signals = assets.All<SignalAsset>();
        var current = node.Annotations.TryGetValue(StateNodes.Trigger.Id, out var value) && value is StableId id
            ? id.Value
            : Guid.Empty;
        StateMachinePanelSections.Label(gui, "Signal");
        var index = IndexOf(signals, current) + 1;
        if (gui.Dropdown([(Content)"None", .. signals.Select(static s => (Content)s.Name)], ref index,
                id: $"fsm/signal/{node.Id}").Changed)
        {
            SetSignal(document, view, node, index > 0 ? signals[index - 1].Asset : null);
        }

        StateMachinePanelSections.Label(gui, "Priority");
        double priority = node.Annotations.TryGetValue(StateNodes.Priority.Id, out var order) && order is int n ? n : 0;
        if (gui.NumberField(ref priority, 1, format: "0", id: $"fsm/priority/{node.Id}").Changed)
        {
            var rounded = (int)Math.Round(priority);
            view.Execute(new SetAnnotationCommand(node.Id, StateNodes.Priority.Id, rounded == 0 ? null : rounded));
        }
    }

    void SetSignal(GraphWorkspaceDocument document, GraphDocumentView view, GraphNode node, SignalAsset? signal)
    {
        if (signal is not null)
        {
            var signals = view.Editor.Document.Registry.Signals;
            if (!signals.TryResolve(new StableId(signal.Id), out _))
            {
                signals.Register(signal.Signal);
            }

            if (!StateMachineAuthoring.AddDependency(document.Asset, signal, assets.Load))
            {
                return;
            }
        }

        view.Execute(new SetAnnotationCommand(node.Id, StateNodes.Trigger.Id,
            signal is null ? null : new StableId(signal.Id)));
    }

    void DrawConditions(Gui gui, GraphWorkspaceDocument document, GraphDocumentView view, GraphNode node,
        TransitionConditions conditions)
    {
        var parameters = assets.All<FloatParameterAsset>().Select(static p => ((ParameterAsset)p.Asset, p.Name))
            .Concat(assets.All<BoolParameterAsset>().Select(static p => ((ParameterAsset)p.Asset, p.Name)))
            .Concat(assets.All<IntParameterAsset>().Select(static p => ((ParameterAsset)p.Asset, p.Name)))
            .ToArray();
        StateMachinePanelSections.Label(gui, "Minimum seconds in state");
        var minimum = conditions.MinimumTimeInState;
        if (gui.NumberField(ref minimum, 0.1, 0, id: $"fsm/minimum/{node.Id}").Changed)
        {
            Store(view, node, conditions with { MinimumTimeInState = minimum });
        }

        StateMachinePanelSections.Label(gui, "Conditions");
        for (var i = 0; i < conditions.All.Count; i++)
        {
            DrawCondition(gui, document, view, node, conditions, i, parameters);
        }

        if (parameters.Length == 0)
        {
            StateMachinePanelSections.Label(gui, "Create a parameter asset to add conditions.");
        }
        else if (gui.Button("Add condition", id: $"fsm/add/{node.Id}")
                 && StateMachineAuthoring.AddDependency(document.Asset, parameters[0].Item1, assets.Load))
        {
            Store(view, node, conditions with
            {
                All = [.. conditions.All, new(parameters[0].Item1.Id, ParameterComparison.Equal, 1)],
            });
        }
    }

    void DrawCondition(Gui gui, GraphWorkspaceDocument document, GraphDocumentView view, GraphNode node,
        TransitionConditions conditions, int i, (ParameterAsset Asset, string Name)[] parameters)
    {
        var condition = conditions.All[i];
        var id = $"fsm/condition/{node.Id}/{i}";
        using var item = gui.Node().ExpandWidth().Direction(Axis.Vertical).Gap(4).Enter();

        var parameter = IndexOf(parameters, condition.Parameter);
        if (gui.Dropdown([.. parameters.Select(static p => (Content)p.Name)], ref parameter, assets.Name(condition.Parameter),
                id: $"{id}/parameter").Changed
            && parameter >= 0
            && StateMachineAuthoring.AddDependency(document.Asset, parameters[parameter].Asset, assets.Load))
        {
            Replace(view, node, conditions, i, condition with { Parameter = parameters[parameter].Asset.Id });
        }

        var comparison = Array.IndexOf(Comparisons, condition.Comparison);
        if (gui.Dropdown([.. Comparisons.Select(static c => (Content)StateMachineAuthoring.Symbol(c))],
                ref comparison, id: $"{id}/comparison").Changed)
        {
            Replace(view, node, conditions, i, condition with { Comparison = Comparisons[comparison] });
        }

        var value = condition.Value;
        if (assets.Load(condition.Parameter) is BoolParameterAsset)
        {
            var on = value > 0.5;
            if (gui.Checkbox(ref on, id: $"{id}/value").Changed)
            {
                Replace(view, node, conditions, i, condition with { Value = on ? 1 : 0 });
            }
        }
        else if (gui.NumberField(ref value, 0.1, format: "0.###", id: $"{id}/value").Changed)
        {
            Replace(view, node, conditions, i, condition with { Value = value });
        }

        if (gui.Button("Remove", id: $"{id}/remove"))
        {
            Store(view, node, conditions with { All = [.. conditions.All.Where((_, at) => at != i)] });
        }
    }

    static void Replace(GraphDocumentView view, GraphNode node, TransitionConditions conditions, int i,
        ParameterCondition condition) =>
        Store(view, node, conditions with { All = [.. conditions.All.Select((c, at) => at == i ? condition : c)] });

    static void Store(GraphDocumentView view, GraphNode node, TransitionConditions conditions) =>
        view.Execute(new SetPayloadCommand(node.Id, conditions));

    static int IndexOf<T>(IReadOnlyList<(T Asset, string Name)> entries, Guid id) where T : DataAsset
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].Asset.Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}
