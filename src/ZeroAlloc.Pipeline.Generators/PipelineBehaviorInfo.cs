#nullable enable
using System.Linq;

namespace ZeroAlloc.Pipeline.Generators;

public sealed class PipelineBehaviorInfo : IEquatable<PipelineBehaviorInfo>
{
    /// <summary>Fully qualified type name, e.g. "global::App.LoggingBehavior".</summary>
    public string BehaviorTypeName { get; }

    public int Order { get; }

    /// <summary>Fully qualified type name this behavior is scoped to, or null for all types.</summary>
    public string? AppliesTo { get; }

    /// <summary>
    /// Number of type parameters on the first public static Handle method found.
    /// -1 means no Handle method was found at all.
    /// A behavior may have more than one Handle, so check with
    /// <see cref="HasValidHandleMethod"/> rather than with this number.
    /// </summary>
    public int HandleMethodTypeParameterCount { get; }

    public PipelineBehaviorInfo(
        string behaviorTypeName,
        int order,
        string? appliesTo,
        int typeParamCount)
    {
        BehaviorTypeName = behaviorTypeName;
        Order = order;
        AppliesTo = appliesTo;
        HandleMethodTypeParameterCount = typeParamCount;
    }

    // Every public static generic Handle of a discovered behavior. Null for an instance built
    // through the public constructor, which knows one type parameter count and no parameter list.
    private readonly HandleSignature[]? _handles;

    internal PipelineBehaviorInfo(
        string behaviorTypeName,
        int order,
        string? appliesTo,
        HandleSignature[] handles)
        : this(behaviorTypeName, order, appliesTo, handles.Length == 0 ? -1 : handles[0].TypeParameterCount)
        => _handles = handles;

    /// <summary>
    /// Returns true when a Handle method exists with the expected number of type parameters.
    /// A discovered behavior is checked against every public static Handle it has, inherited ones
    /// included.
    /// </summary>
    public bool HasValidHandleMethod(int expectedTypeParamCount)
        => _handles is null || _handles.Length == 0
            ? HandleMethodTypeParameterCount == expectedTypeParamCount
            : _handles.Any(h => h.TypeParameterCount == expectedTypeParamCount);

    // One Handle has to fit the whole shape. The shape names the parameters it passes; a Handle
    // may take more before next, as an asynchronous Validation behavior does with its token.
    internal bool HasValidHandleMethod(PipelineShape shape)
    {
        var typeParamCount = shape.HandleTypeParameterCount;
        if (_handles is null)
            return HandleMethodTypeParameterCount == typeParamCount;

        var threadsState = shape.State != null;
        var namedParameters = (shape.OuterParameterNames?.Length ?? 0) + (threadsState ? 1 : 0);

        // What the emitter passes as type arguments, the state type last.
        var typeArguments = (shape.TypeArguments ?? System.Array.Empty<string>()).ToList();
        if (shape.State != null) typeArguments.Add(shape.State.TypeName);
        var arguments = typeArguments.ToArray();

        return _handles.Any(h => h.TypeParameterCount == typeParamCount
            && h.ParametersBeforeNext >= namedParameters
            && HandleSignature.Matches(h.ForwardedPairs, arguments)
            && (!threadsState || HandleSignature.Matches(h.StatePair, arguments)));
    }

    public bool Equals(PipelineBehaviorInfo? other)
    {
        if (other is null) return false;
        return BehaviorTypeName == other.BehaviorTypeName
            && Order == other.Order
            && AppliesTo == other.AppliesTo
            && HandleMethodTypeParameterCount == other.HandleMethodTypeParameterCount
            && SameHandles(_handles, other._handles);
    }

    private static bool SameHandles(HandleSignature[]? left, HandleSignature[]? right)
        => left is null || right is null ? left is null && right is null : left.SequenceEqual(right);

    public override bool Equals(object? obj) => Equals(obj as PipelineBehaviorInfo);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 17;
            hash = hash * 31 + BehaviorTypeName.GetHashCode();
            hash = hash * 31 + Order.GetHashCode();
            hash = hash * 31 + (AppliesTo?.GetHashCode() ?? 0);
            hash = hash * 31 + HandleMethodTypeParameterCount.GetHashCode();
            foreach (var handle in _handles ?? System.Array.Empty<HandleSignature>())
                hash = hash * 31 + handle.GetHashCode();
            return hash;
        }
    }

    public static bool operator ==(PipelineBehaviorInfo? left, PipelineBehaviorInfo? right)
        => left is null ? right is null : left.Equals(right);

    public static bool operator !=(PipelineBehaviorInfo? left, PipelineBehaviorInfo? right)
        => !(left == right);
}
