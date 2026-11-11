namespace Turian.Engine.StateMachine;

/// <summary>Marks a class or record whose TypeId is the asset id of the parameter holding a <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The value type: float, bool or int.</typeparam>
public interface IParameterKey<T> where T : unmanaged;

/// <summary>
/// A designer-authored value, such as "Speed", that transition conditions read and each running machine holds on its
/// own. The asset id is its identity; list the parameters a graph uses in its <see cref="GraphAsset.Dependencies"/>.
/// </summary>
[TypeId("0b6f4f5e-6a53-4a0f-9d0f-6a1a2f2b9c10")]
public abstract class ParameterAsset : DataAsset
{
    /// <summary>The name tools show; never used to resolve the parameter.</summary>
    public string DisplayName { get; set; } = "";

    internal abstract double DefaultNumber { get; }
}

/// <summary>A number parameter.</summary>
[TypeId("7a3f1a52-2f43-4d0d-8a6a-4b0c1c0b7d21")]
[CreateAssetMenu(fileName: "New Float Parameter.dataasset", path: "State Machine/Float Parameter")]
public sealed class FloatParameterAsset : ParameterAsset
{
    /// <summary>The value of a machine that never set it.</summary>
    public float Default { get; set; }

    internal override double DefaultNumber => Default;
}

/// <summary>A true or false parameter.</summary>
[TypeId("c2d9a0e4-58c1-4f3b-9d2e-0f6b4a7e1a32")]
[CreateAssetMenu(fileName: "New Bool Parameter.dataasset", path: "State Machine/Bool Parameter")]
public sealed class BoolParameterAsset : ParameterAsset
{
    /// <summary>The value of a machine that never set it.</summary>
    public bool Default { get; set; }

    internal override double DefaultNumber => Default ? 1 : 0;
}

/// <summary>A whole number parameter.</summary>
[TypeId("e4a1c7b9-3d08-4a6e-b5f4-91c2d8e6f043")]
[CreateAssetMenu(fileName: "New Int Parameter.dataasset", path: "State Machine/Int Parameter")]
public sealed class IntParameterAsset : ParameterAsset
{
    /// <summary>The value of a machine that never set it.</summary>
    public int Default { get; set; }

    internal override double DefaultNumber => Default;
}

static class ParameterKeyIdentity<T>
{
    static readonly Lazy<Guid> Identity = new(static () => TypeRegistry.GetKeyIdOrThrow(typeof(T)));

    internal static Guid Id => Identity.Value;
}

/// <summary>Remembers the parameter assets each graph registry was given, so conditions can read their defaults.
/// </summary>
sealed class ParameterRegistrar : IGraphDependencyRegistrar
{
    static readonly ConditionalWeakTable<GraphTypeRegistry, Dictionary<Guid, ParameterAsset>> Declared = [];

    /// <inheritdoc />
    public void Register(DataAsset dependency, GraphTypeRegistry registry)
    {
        if (dependency is ParameterAsset parameter)
        {
            Declared.GetOrCreateValue(registry)[parameter.Id] = parameter;
        }
    }

    internal static ParameterAsset? Find(GraphTypeRegistry registry, Guid id) =>
        Declared.TryGetValue(registry, out var parameters) ? parameters.GetValueOrDefault(id) : null;
}
