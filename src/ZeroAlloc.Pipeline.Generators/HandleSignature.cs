#nullable enable
using System;

namespace ZeroAlloc.Pipeline.Generators;

/// <summary>
/// What the diagnostic rules need to know about one public static generic <c>Handle</c>, as plain
/// values, so <see cref="PipelineBehaviorInfo"/> stays equatable for incremental generators.
/// <para>
/// A conversion that does not hold between the declared types may still hold for the types a shape
/// puts in place of the type parameters, so discovery keeps such a pair of types for the rules to
/// compare. In a pair, type parameter <c>i</c> is written <c>`i</c>.
/// </para>
/// </summary>
/// <param name="TypeParameterCount">The number of type parameters.</param>
/// <param name="ParametersBeforeNext">
/// The number of parameters before the <c>next</c> delegate, which takes exactly that many; -1 when
/// there is no such delegate.
/// </param>
/// <param name="ForwardedPairs">
/// The parameters of <c>next</c> that do not convert to the <c>Handle</c> parameter at the same
/// position as declared, or null when all of them do.
/// </param>
/// <param name="StatePair">
/// The second parameter and the last type parameter, the state type, when the one does not accept
/// the other as declared, or null when it does.
/// </param>
internal readonly record struct HandleSignature(
    int TypeParameterCount,
    int ParametersBeforeNext,
    string? ForwardedPairs,
    string? StatePair)
{
    private const char PairSeparator = '\n';
    private const char SideSeparator = '\t';

    public static string Pair(string left, string right) => left + SideSeparator + right;

    public static string? Join(System.Collections.Generic.List<string> pairs)
        => pairs.Count == 0 ? null : string.Join(PairSeparator.ToString(), pairs);

    /// <summary>
    /// True when every pair names one type once <paramref name="typeArguments"/> stand in for the
    /// type parameters.
    /// </summary>
    public static bool Matches(string? pairs, string[] typeArguments)
    {
        if (pairs is null) return true;

        foreach (var pair in pairs.Split(PairSeparator))
        {
            var sides = pair.Split(SideSeparator);
            if (!string.Equals(
                    Substitute(sides[0], typeArguments),
                    Substitute(sides[1], typeArguments),
                    StringComparison.Ordinal))
            {
                return false;
            }
        }
        return true;
    }

    // Writes the type arguments in, and drops what two spellings of one type differ in.
    private static string Substitute(string type, string[] typeArguments)
    {
        // From the last index down, so `1 does not eat the front of `10.
        for (var i = typeArguments.Length - 1; i >= 0; i--)
            type = type.Replace("`" + i, typeArguments[i]);

        return type.Replace("global::", "").Replace("?", "").Replace(" ", "");
    }
}
