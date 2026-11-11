using Microsoft.Extensions.DependencyInjection;

namespace Turian.Editor.StateMachine;

/// <summary>
/// Adds state machines to the running studio while the brick's editor code is loaded: the node types, the card labels
/// and the State Machine panel of graph documents.
/// </summary>
public sealed class StateMachineLivePlugin : ILivePlugin
{
    /// <inheritdoc />
    public IDisposable Activate(LivePluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var assets = new StateMachineAssets(context.Services.GetService<AssetDatabase>());
        var withdrawals = new Withdrawals();
        try
        {
            withdrawals.Add(GraphTypeModules.Add(new StateMachineNodes()).Dispose);
            withdrawals.Add(GraphViewDecorators.Add(new StateMachineViewDecorator(assets)).Dispose);
            context.Panels.Register(PanelDescriptor.ForDocuments(StateMachinePanel.PanelId, "State Machine",
                PanelPlacement.Right, [GraphDocumentKind.KindId], (services, document) =>
                    new StateMachinePanel(services.GetRequiredService<AssetWorkspace>(), document.Id, assets)));
            withdrawals.Add(() => context.Panels.Remove(StateMachinePanel.PanelId));
        }
        catch
        {
            withdrawals.Dispose();
            throw;
        }

        return withdrawals;
    }

    // Withdraws the newest contribution first.
    sealed class Withdrawals : IDisposable
    {
        readonly Stack<Action> actions = new();

        public void Add(Action withdraw) => actions.Push(withdraw);

        public void Dispose()
        {
            while (actions.TryPop(out var withdraw))
            {
                withdraw();
            }
        }
    }
}
