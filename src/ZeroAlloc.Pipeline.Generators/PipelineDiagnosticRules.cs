#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace ZeroAlloc.Pipeline.Generators;

public static class PipelineDiagnosticRules
{
    /// <summary>
    /// Returns behaviors that do not have a valid <c>Handle</c> method
    /// with the expected number of type parameters.
    /// Map these to your own diagnostic ID (e.g. ZAM005, ZV005).
    /// </summary>
    public static IEnumerable<PipelineBehaviorInfo> FindMissingHandleMethod(
        IEnumerable<PipelineBehaviorInfo> behaviors,
        int expectedTypeParamCount)
        => behaviors.Where(b => !b.HasValidHandleMethod(expectedTypeParamCount));

    /// <summary>
    /// Returns behaviors that do not have a valid <c>Handle</c> method for <paramref name="shape"/>.
    /// A valid one has <see cref="PipelineShape.HandleTypeParameterCount"/> type parameters, which
    /// includes the state type when the shape threads a <see cref="PipelineShape.State"/>, and ends
    /// in a <c>next</c> delegate that takes the parameters before it, apart from optional ones after
    /// it. Those parameters are at least as many as <see cref="PipelineShape.OuterParameterNames"/>
    /// plus the state, which comes second. The <c>next</c> delegate's parameters and the state must
    /// fit those parameters, as declared or with the shape's type arguments in place of the type
    /// parameters. An interface or unsealed class where the shape supplies the type is accepted,
    /// since the shape's type may derive from it. The types of the other parameters are not compared with the shape, and a
    /// parameter beyond the ones the shape names is accepted.
    /// <para>
    /// A behavior built through the public <see cref="PipelineBehaviorInfo"/> constructor carries
    /// no parameter list, so only its type parameter count is checked.
    /// </para>
    /// Map these to your own diagnostic ID (e.g. ZAM005, ZV005).
    /// </summary>
    public static IEnumerable<PipelineBehaviorInfo> FindMissingHandleMethod(
        IEnumerable<PipelineBehaviorInfo> behaviors,
        PipelineShape shape)
    {
        if (shape == null) throw new System.ArgumentNullException(nameof(shape));
        return behaviors.Where(b => !b.HasValidHandleMethod(shape));
    }

    /// <summary>
    /// Returns types that carry <c>[PipelineBehavior]</c> but do not implement
    /// <c>ZeroAlloc.Pipeline.IPipelineBehavior</c>. Discovery leaves them out of the pipeline, so
    /// they silently never run. <see cref="PipelineBehaviorCandidateInfo.IsStatic"/> tells a static
    /// class, which cannot implement an interface, apart from a class that forgot it.
    /// Map these to your own diagnostic ID, reported as a Warning.
    /// </summary>
    public static IEnumerable<PipelineBehaviorCandidateInfo> FindMissingPipelineBehaviorInterface(
        IEnumerable<PipelineBehaviorCandidateInfo> candidates)
        => candidates.Where(c => !c.ImplementsPipelineBehavior);

    /// <summary>
    /// Returns groups of behaviors that share the same <see cref="PipelineBehaviorInfo.Order"/> value.
    /// Only groups with more than one entry are returned.
    /// Map these to your own diagnostic ID (e.g. ZAM006, ZV006).
    /// </summary>
    public static IEnumerable<IGrouping<int, PipelineBehaviorInfo>> FindDuplicateOrders(
        IEnumerable<PipelineBehaviorInfo> behaviors)
        => behaviors
            .GroupBy(b => b.Order)
            .Where(g => g.Count() > 1);
}
