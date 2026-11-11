namespace Turian.Engine.StateMachine;

/// <summary>
/// A designer-authored signal, such as "Alert" or "Lost sight", that transitions wait for. The asset id is the signal's
/// identity, so renaming or moving the asset never breaks a graph. List the signals a graph uses in its
/// <see cref="GraphAsset.Dependencies"/>.
/// </summary>
[TypeId("55973d35-3082-4247-a3e3-93819a88d921")]
[CreateAssetMenu(fileName: "New Signal.dataasset", path: "State Machine/Signal")]
public sealed class SignalAsset : DataAsset
{
    /// <summary>The name tools show; never used to resolve the signal.</summary>
    public string DisplayName { get; set; } = "";

    /// <summary>The graph signal this asset declares.</summary>
    [JsonIgnore]
    public SignalType Signal => new(new StableId(Id), DisplayName.Length > 0 ? DisplayName : Id.ToString());
}

/// <summary>Registers the signal assets a graph depends on, each once.</summary>
sealed class SignalRegistrar : IGraphDependencyRegistrar
{
    /// <inheritdoc />
    public void Register(DataAsset dependency, GraphTypeRegistry registry)
    {
        if (dependency is SignalAsset asset && !registry.Signals.TryResolve(new StableId(asset.Id), out _))
        {
            registry.Signals.Register(asset.Signal);
        }
    }
}
