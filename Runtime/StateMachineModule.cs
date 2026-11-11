namespace Turian.Engine.StateMachine;

/// <summary>Adds the state machine node types and signal assets to the session's graph types.</summary>
public sealed class StateMachineModule : IEngineServiceModule
{
    /// <inheritdoc />
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IGraphTypeModule, StateMachineNodes>();
        services.AddSingleton<IGraphDependencyRegistrar, SignalRegistrar>();
        services.AddSingleton<IGraphDependencyRegistrar, ParameterRegistrar>();
    }
}
