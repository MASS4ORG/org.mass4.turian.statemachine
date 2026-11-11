namespace Turian.StateMachine.Tests;

/// <summary>State machine graphs run through runners and through a host that owns the instances.</summary>
public sealed class StateMachineTests : IDisposable
{
    readonly Machine machine = new();

    /// <summary>Disposes the services.</summary>
    public void Dispose() => machine.Dispose();

    /// <summary>A started runner is in the named initial state.</summary>
    [Fact]
    public void Start_EntersTheNamedState()
    {
        var runner = machine.Run();

        Assert.Empty(runner.Diagnostics);
        Assert.Equal("Patrol", runner.CurrentStateName());
        Assert.Null(runner.Machine().FiredTransition);
    }

    /// <summary>A signal listed in the dependencies moves the machine, and After fires at its time.</summary>
    [Fact]
    public void SignalAndAfter_FireAndAreReported()
    {
        var runner = machine.Run();

        Assert.True(runner.Raise(machine.Alert));
        runner.OnFixedUpdate(0.5f);
        Assert.Equal("Chase", runner.CurrentStateName());
        Assert.Equal(machine.AlertTransition, runner.Machine().FiredTransition);
        Assert.Equal(0, runner.Machine().TimeInState);

        runner.OnFixedUpdate(1.5f);
        Assert.Equal("Chase", runner.CurrentStateName());
        Assert.Null(runner.Machine().FiredTransition);
        Assert.Equal(1.5, runner.Machine().TimeInState);
        runner.OnFixedUpdate(0.5f);
        Assert.Equal("Attack", runner.CurrentStateName());
        Assert.NotNull(runner.Machine().FiredTransition);
    }

    /// <summary>A higher priority condition wins over the signal raised on the same tick.</summary>
    [Fact]
    public void Priority_DecidesBetweenTransitions()
    {
        var runner = machine.Run();

        runner.Raise(machine.Alert);
        Assert.True(runner.Set<SpeedKey>(6f));
        runner.OnFixedUpdate(0.1f);

        Assert.Equal("Attack", runner.CurrentStateName());
        Assert.Equal(machine.Rush, runner.Machine().FiredTransition);
    }

    /// <summary>All conditions and the minimum time must hold.</summary>
    [Fact]
    public void Conditions_NeedAllOfThemAndTheMinimumTime()
    {
        var runner = machine.Run();
        runner.Set(machine.Speed, 6);
        runner.OnFixedUpdate(0.1f);
        runner.Set(machine.Speed, 0);

        runner.OnFixedUpdate(0.6f);
        Assert.Equal("Attack", runner.CurrentStateName());
        runner.Set(machine.Ammo, 3);
        runner.Set(machine.Grounded, false);
        runner.OnFixedUpdate(0.1f);
        Assert.Equal("Attack", runner.CurrentStateName());
        runner.Set(machine.Grounded, true);
        runner.OnFixedUpdate(0.1f);

        Assert.Equal("Patrol", runner.CurrentStateName());
        Assert.Equal(machine.Calm, runner.Machine().FiredTransition);
    }

    /// <summary>An exit time holds a transition until the host reports that much of the state.</summary>
    [Fact]
    public void ExitTime_WaitsForTheStateProgress()
    {
        var document = machine.Asset.Load(machine.Types.Registry).Document!;
        var editor = new GraphEditor(document);
        Assert.True(editor.Execute(new SetAnnotationCommand(machine.AlertTransition, StateMachineNodes.ExitTime.Id, 1.0))
            .Succeeded);
        machine.Asset.Save(document);
        var run = machine.Run().Machine();

        run.SetStateProgress(0.5);
        run.Raise(machine.Alert);
        Assert.False(run.Update(0.1));
        run.SetStateProgress(1);
        run.Raise(machine.Alert);

        Assert.True(run.Update(0.1));
        Assert.Equal(machine.AlertTransition, run.FiredTransition);
    }

    /// <summary>The minimum time holds a transition whose conditions are already true.</summary>
    [Fact]
    public void MinimumTime_HoldsTheTransition()
    {
        var runner = machine.Run();
        runner.Set(machine.Ammo, 3);
        runner.Set(machine.Speed, 6);
        runner.OnFixedUpdate(0.1f);
        runner.Set(machine.Speed, 0);

        runner.OnFixedUpdate(0.2f);

        Assert.Equal("Attack", runner.CurrentStateName());
    }

    /// <summary>Runners of one graph have their own state and values.</summary>
    [Fact]
    public void Runners_DoNotShareStateOrValues()
    {
        var first = machine.Run();
        var second = machine.Run();

        first.Set(machine.Speed, 9);
        first.OnFixedUpdate(0.1f);
        second.OnFixedUpdate(0.1f);

        Assert.Same(first.Instances, second.Instances);
        Assert.Equal("Attack", first.CurrentStateName());
        Assert.Equal("Patrol", second.CurrentStateName());
        Assert.Equal(9, first.Get(machine.Speed));
        Assert.Equal(1, second.Get(machine.Speed));
        Assert.Equal(1, second.Machine().GetFloat<SpeedKey>());
    }

    /// <summary>A restarted runner starts from the defaults even when it reuses a record.</summary>
    [Fact]
    public void Restart_ForgetsValues()
    {
        var runner = machine.Run();
        runner.Set(machine.Speed, 9);

        runner.OnEnable();

        Assert.Equal(1, runner.Get(machine.Speed));
        Assert.True(runner.Get(machine.Grounded));
        Assert.Equal(0, runner.Get(machine.Ammo));
    }

    /// <summary>Unused signals and parameters, and stopped runners, are refused.</summary>
    [Fact]
    public void Unused_ReturnsFalse()
    {
        var runner = machine.Run();

        Assert.False(runner.Raise(new SignalAsset()));
        Assert.False(runner.Set(new FloatParameterAsset(), 1));
        Assert.False(runner.Set<UnusedKey>(1));
        runner.OnDisable();
        Assert.False(runner.Raise(machine.Alert));
        Assert.False(runner.Set(machine.Speed, 1));
        Assert.Null(runner.CurrentState());
        Assert.Null(runner.CurrentStateName());
        Assert.False(runner.Machine().Update(1));
    }

    /// <summary>A host that owns the instances learns of each transition without allocating.</summary>
    [Fact]
    public void Host_UpdatesWithoutAllocating()
    {
        var instances = machine.Types.Instances(machine.Asset, out _)!;
        var host = new StateMachineInstance(instances, instances.Start());
        // Returns how many of the three expected transitions were reported.
        int Cycle()
        {
            host.Set(machine.Speed, 6);
            host.Update(0.1);
            var reported = host.FiredTransition == machine.Rush ? 1 : 0;
            host.Set(machine.Speed, 0);
            host.Set(machine.Ammo, 1);
            host.Update(1);
            reported += host.FiredTransition == machine.Calm ? 1 : 0;
            host.Raise(machine.Alert);
            host.Update(0.1);
            reported += host.FiredTransition == machine.AlertTransition ? 1 : 0;
            host.Update(0);
            reported += host.FiredTransition is null ? 1 : 0;
            host.Update(2);
            reported += host.State!.Id == machine.Attack ? 1 : 0;
            host.Update(1);
            return reported;
        }

        Assert.Equal(5, Cycle());
        var total = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            total += Cycle();
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(500, total);
        Assert.Equal(0, allocated);
    }

    /// <summary>Saving and loading keeps names, delays, conditions, triggers and priorities.</summary>
    [Fact]
    public void SaveAndLoad_KeepThePayloads()
    {
        var document = machine.Asset.Load(machine.Types.Registry).Document!;

        Assert.Contains(document.Nodes, static n => n.Payload is StateName { Name: "Chase" });
        Assert.Contains(document.Nodes, static n => n.Payload is TransitionDelay { Seconds: 2 });
        var calm = Assert.IsType<TransitionConditions>(document.GetNode(machine.Calm).Payload);
        Assert.Equal(0.5, calm.MinimumTimeInState);
        Assert.Equal(new(machine.Ammo.Id, ParameterComparison.Greater, 0), calm.All[1]);
        Assert.Equal(1, document.GetNode(machine.Rush).Annotations[StateNodes.Priority.Id]);
        Assert.Equal(StateNodes.Transition.Id, document.GetNode(machine.AlertTransition).TypeId);
    }

    /// <summary>Every comparison, on both sides of its boundary.</summary>
    [Theory]
    [InlineData(ParameterComparison.Equal, 2, 2, true)]
    [InlineData(ParameterComparison.NotEqual, 2, 2, false)]
    [InlineData(ParameterComparison.Greater, 2, 2, false)]
    [InlineData(ParameterComparison.GreaterOrEqual, 2, 2, true)]
    [InlineData(ParameterComparison.Less, 1, 2, true)]
    [InlineData(ParameterComparison.LessOrEqual, 3, 2, false)]
    public void Comparisons(ParameterComparison comparison, float speed, double value, bool fires)
    {
        var types = machine.Types;
        var asset = new GraphAsset();
        var editor = new GraphEditor(new GraphDocument(types.Registry, asset.GraphId));
        var from = StateGraphBuilder.AddState(editor);
        var to = StateGraphBuilder.AddState(editor, StateMachineNodes.State);
        StateGraphBuilder.Start(editor, StateGraphBuilder.AddEntry(editor), from.Enter);
        var node = new AddNodeCommand(StateMachineNodes.Condition,
            new TransitionConditions(0, [new(machine.Speed.Id, comparison, value)]));
        editor.Execute(new CompositeCommand("Add", [
            node, new ConnectCommand(from.Exit.Id, node.PortId(StateNodes.FromKey)),
            new ConnectCommand(node.PortId(StateNodes.ToKey), to.Enter.Id),
        ]));
        asset.Save(editor.Document);
        var instances = types.Instances(asset, out _)!;
        var host = new StateMachineInstance(instances, instances.Start());

        host.Set(machine.Speed, speed);

        Assert.Equal(fires, host.Update(0.1));
    }
}
