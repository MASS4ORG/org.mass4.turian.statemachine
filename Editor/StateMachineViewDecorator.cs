namespace Turian.Editor.StateMachine;

/// <summary>Titles state cards with their names and badges transitions with what makes them fire.</summary>
/// <param name="assets">Names the signals and parameters.</param>
public sealed class StateMachineViewDecorator(StateMachineAssets assets) : IGraphViewDecorator
{
    /// <inheritdoc />
    public void Decorate(GraphDocumentView view, GraphTypes types)
    {
        ArgumentNullException.ThrowIfNull(view);
        var title = view.NodeTitle;
        view.NodeTitle = node => node.Payload is StateName state
            ? state.Name
            : title?.Invoke(node) ?? node.TypeId.ToString();
        var badges = view.NodeBadges;
        view.NodeBadges = node => StateMachineAuthoring.Describe(node, assets.Name) is { } text
            ? [.. badges?.Invoke(node) ?? [], text]
            : badges?.Invoke(node) ?? [];
    }
}
