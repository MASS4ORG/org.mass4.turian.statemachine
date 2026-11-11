namespace Turian.Engine.StateMachine;

/// <summary>State machine operations on a <see cref="GraphRunnerComponent"/>.</summary>
public static class StateMachineRunner
{
    /// <summary>The runner's machine; a stopped one while the runner is stopped.</summary>
    public static StateMachineInstance Machine(this GraphRunnerComponent runner)
    {
        ArgumentNullException.ThrowIfNull(runner);
        return runner.Instances is { } instances ? new(instances, runner.Instance) : default;
    }

    /// <inheritdoc cref="StateMachineInstance.Raise"/>
    public static bool Raise(this GraphRunnerComponent runner, SignalAsset signal) => runner.Machine().Raise(signal);

    /// <inheritdoc cref="StateMachineInstance.State"/>
    public static GraphNode? CurrentState(this GraphRunnerComponent runner) => runner.Machine().State;

    /// <summary>The name of the runner's current state, or null when stopped or the state is unnamed.</summary>
    public static string? CurrentStateName(this GraphRunnerComponent runner) =>
        (runner.CurrentState()?.Payload as StateName)?.Name;

    /// <inheritdoc cref="StateMachineInstance.Set(FloatParameterAsset, float)"/>
    public static bool Set(this GraphRunnerComponent runner, FloatParameterAsset parameter, float value) =>
        runner.Machine().Set(parameter, value);

    /// <inheritdoc cref="StateMachineInstance.Set(FloatParameterAsset, float)"/>
    public static bool Set(this GraphRunnerComponent runner, BoolParameterAsset parameter, bool value) =>
        runner.Machine().Set(parameter, value);

    /// <inheritdoc cref="StateMachineInstance.Set(FloatParameterAsset, float)"/>
    public static bool Set(this GraphRunnerComponent runner, IntParameterAsset parameter, int value) =>
        runner.Machine().Set(parameter, value);

    /// <inheritdoc cref="StateMachineInstance.Set(FloatParameterAsset, float)"/>
    public static bool Set<TKey>(this GraphRunnerComponent runner, float value) where TKey : IParameterKey<float> =>
        runner.Machine().Set<TKey>(value);

    /// <inheritdoc cref="StateMachineInstance.Set(FloatParameterAsset, float)"/>
    public static bool Set<TKey>(this GraphRunnerComponent runner, bool value) where TKey : IParameterKey<bool> =>
        runner.Machine().Set<TKey>(value);

    /// <inheritdoc cref="StateMachineInstance.Set(FloatParameterAsset, float)"/>
    public static bool Set<TKey>(this GraphRunnerComponent runner, int value) where TKey : IParameterKey<int> =>
        runner.Machine().Set<TKey>(value);

    /// <inheritdoc cref="StateMachineInstance.Get(FloatParameterAsset)"/>
    public static float Get(this GraphRunnerComponent runner, FloatParameterAsset parameter) =>
        runner.Machine().Get(parameter);

    /// <inheritdoc cref="StateMachineInstance.Get(FloatParameterAsset)"/>
    public static bool Get(this GraphRunnerComponent runner, BoolParameterAsset parameter) =>
        runner.Machine().Get(parameter);

    /// <inheritdoc cref="StateMachineInstance.Get(FloatParameterAsset)"/>
    public static int Get(this GraphRunnerComponent runner, IntParameterAsset parameter) =>
        runner.Machine().Get(parameter);
}
