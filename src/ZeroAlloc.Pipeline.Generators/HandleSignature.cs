#nullable enable
namespace ZeroAlloc.Pipeline.Generators;

/// <summary>
/// What the diagnostic rules need to know about one public static generic <c>Handle</c>, as plain
/// values, so <see cref="PipelineBehaviorInfo"/> stays equatable for incremental generators.
/// Only counts: the shape names its types as text, so types are left to the compiler.
/// </summary>
/// <param name="TypeParameterCount">The number of type parameters.</param>
/// <param name="ParametersBeforeNext">
/// The number of parameters before the <c>next</c> delegate, which takes exactly that many; -1 when
/// there is no such delegate.
/// </param>
internal readonly record struct HandleSignature(
    int TypeParameterCount,
    int ParametersBeforeNext);
