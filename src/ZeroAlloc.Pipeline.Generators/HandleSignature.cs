#nullable enable
namespace ZeroAlloc.Pipeline.Generators;

/// <summary>
/// What the diagnostic rules need to know about one public static generic <c>Handle</c>, as plain
/// values, so <see cref="PipelineBehaviorInfo"/> stays equatable for incremental generators.
/// </summary>
/// <param name="TypeParameterCount">The number of type parameters.</param>
/// <param name="ParametersBeforeNext">
/// The number of parameters before the <c>next</c> delegate, which takes exactly those; -1 when
/// there is no such delegate.
/// </param>
/// <param name="SecondParameterTakesState">
/// Whether the second parameter accepts the last type parameter, which is the state type.
/// </param>
internal readonly record struct HandleSignature(
    int TypeParameterCount,
    int ParametersBeforeNext,
    bool SecondParameterTakesState);
