# State Machine

`org.mass4.turian.statemachine` adds designer-authored state machine graphs to Turian projects: named states, signal, timed and condition transitions, and typed parameters. It depends on `org.mass4.turian.graph`.

## Author

Create a graph (`Graph/Graph`), signals and parameters (`State Machine/...`). In the graph editor add `Entry`, `Named State` and transition nodes (`Transition`, `After`, `Condition`) and connect them `Entry -> State -> transition -> State`. The State Machine panel edits the selected node: state name, delay, signal, priority and conditions. Picking a signal or parameter lists it in the graph's `Dependencies`; graphs built in code must list them too.

A transition waits for its signal, if it has one, all its conditions, and its exit time: the fraction of the source state that must have played, which a host with a notion of state length reports with `SetStateProgress`. A node payload that reads parameters implements `IParameterPayload`, so machines accept values for them. The highest priority transition that can fire wins, one per tick.

## Run

A `GraphRunnerComponent` advances the machine on the fixed tick. Each runner has its own state and values.

```csharp
[SerializeField] SignalAsset alert;
[SerializeField] FloatParameterAsset speed;

runner.Set(speed, 4.5f);
runner.Raise(alert);
var state = runner.CurrentState();
var fired = runner.Machine().FiredTransition;
```

`Set` and `Raise` return false when the graph does not use the asset. Code can name a parameter by type instead; its `TypeId` is the parameter asset's id:

```csharp
[TypeId("...")] sealed class Speed : IParameterKey<float>;

runner.Set<Speed>(4.5f);
```

## Run it yourself

A host such as an animator owns the instances and drives them once per frame. Neither call allocates after an instance's first use.

```csharp
var instances = types.Instances(graph, out var diagnostics)!;
var machine = new StateMachineInstance(instances, instances.Start());

machine.Set(speed, 4.5f);
if (machine.Update(deltaSeconds))
{
    var transition = machine.FiredTransition;
}
var stateId = machine.State!.Id;
var time = machine.TimeInState;
```

A custom transition type is evaluated but not reported by `FiredTransition`.
