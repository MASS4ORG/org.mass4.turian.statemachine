using Turian.Editor.StateMachine;

namespace Turian.StateMachine.Tests;

/// <summary>What the studio does to a graph when a designer edits a machine.</summary>
public sealed class AuthoringTests
{
    /// <summary>A dependency is listed once, and references not resolved yet survive the edit.</summary>
    [Fact]
    public void AddDependency_KeepsUnresolvedReferences()
    {
        var alert = new SignalAsset();
        var speed = new FloatParameterAsset();
        var saved = new GraphAsset { Dependencies = [alert] };
        var graph = (GraphAsset)Serializer.LoadData<DataAsset>(Serializer.Serialize<DataAsset>(saved))!;

        Assert.False(StateMachineAuthoring.AddDependency(graph, speed, static _ => null));
        Assert.True(StateMachineAuthoring.AddDependency(graph, speed, id => id == alert.Id ? alert : null));
        Assert.True(StateMachineAuthoring.AddDependency(graph, speed, static _ => null));

        Assert.Equal([alert.Id, speed.Id], graph.Dependencies.Select(static d => d.Id));
        var written = Serializer.Serialize<DataAsset>(graph);
        Assert.Contains(alert.Id.ToString(), written);
        Assert.Contains(speed.Id.ToString(), written);
    }

    /// <summary>Card labels say what makes a transition fire.</summary>
    [Fact]
    public void Describe_NamesTheSignalAndConditions()
    {
        using var machine = new Machine();
        var document = machine.Asset.Load(machine.Types.Registry).Document!;
        string Name(Guid id) => id == machine.Alert.Id ? "Alert" : id == machine.Ammo.Id ? "Ammo" : "Grounded";

        Assert.Equal("on Alert", StateMachineAuthoring.Describe(document.GetNode(machine.AlertTransition), Name));
        Assert.Equal("Grounded = 1, Ammo > 0, min 0.5 s",
            StateMachineAuthoring.Describe(document.GetNode(machine.Calm), Name));
        Assert.Null(StateMachineAuthoring.Describe(document.GetNode(machine.Attack), Name));
    }
}
