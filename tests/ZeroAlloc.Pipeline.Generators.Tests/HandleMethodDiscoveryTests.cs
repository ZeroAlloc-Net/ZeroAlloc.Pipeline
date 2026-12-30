using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ZeroAlloc.Pipeline.Generators.Tests;

/// <summary>
/// #193: every public static <c>Handle</c> of a behavior counts, not only the first one, and the
/// shape overload of <c>FindMissingHandleMethod</c> counts the parameters too.
/// </summary>
public class HandleMethodDiscoveryTests
{
    // A Mediator-like pipeline: Handle<TRequest, TResponse, TState>(request, state, ct, next).
    private static readonly PipelineShape SendShape = new()
    {
        TypeArguments = ["global::Ping", "string"],
        OuterParameterNames = ["request", "ct"],
        LambdaParameterPrefixes = ["r", "c"],
        InnermostBodyTemplate = "body",
        State = new PipelineState { TypeName = "global::System.IServiceProvider", Argument = "_services" },
    };

    private const string OldHandle = """
        public static ValueTask<TResponse> Handle<TRequest, TResponse>(
            TRequest request, CancellationToken ct,
            Func<TRequest, CancellationToken, ValueTask<TResponse>> next)
            => next(request, ct);
        """;

    private const string NewHandle = """
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, TState state, CancellationToken ct,
            Func<TRequest, TState, CancellationToken, ValueTask<TResponse>> next)
            => next(request, state, ct);
        """;

    private static PipelineBehaviorInfo Discover(string members, string declarations = "", string baseClass = "")
    {
        var source = $$"""
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ZeroAlloc.Pipeline;

            {{declarations}}

            [PipelineBehavior]
            public class Behavior : {{baseClass}} IPipelineBehavior
            {
                {{members}}
            }
            """;

        var compilation = CSharpCompilation.Create(
            "TestAssembly",
            [CSharpSyntaxTree.ParseText(source)],
            ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                .Split(Path.PathSeparator)
                .Append(typeof(IPipelineBehavior).Assembly.Location)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        return Assert.Single(PipelineBehaviorDiscoverer.Discover(compilation));
    }

    private static bool IsMissing(PipelineBehaviorInfo behavior, PipelineShape shape)
        => PipelineDiagnosticRules.FindMissingHandleMethod([behavior], shape).Any();

    [Fact]
    public void OldOverloadDeclaredFirst_IsValid()
    {
        var behavior = Discover(OldHandle + Environment.NewLine + NewHandle);

        Assert.True(behavior.HasValidHandleMethod(3));
        Assert.Empty(PipelineDiagnosticRules.FindMissingHandleMethod([behavior], 3));
        Assert.False(IsMissing(behavior, SendShape));
    }

    [Fact]
    public void NewOverloadOnABaseClass_IsValid()
    {
        var behavior = Discover(OldHandle, $"public class Base {{ {NewHandle} }}", "Base,");

        Assert.True(behavior.HasValidHandleMethod(3));
        Assert.False(IsMissing(behavior, SendShape));
    }

    [Theory]
    // No state parameter, although the type parameter count is right.
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, CancellationToken ct,
            Func<TRequest, CancellationToken, ValueTask<TResponse>> next)
            => next(request, ct);
        """)]
    // The next delegate does not take the state.
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, TState state, CancellationToken ct,
            Func<TRequest, CancellationToken, ValueTask<TResponse>> next)
            => next(request, ct);
        """)]
    // A declared trailing parameter, the cancellation token, is missing.
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, TState state,
            Func<TRequest, TState, ValueTask<TResponse>> next)
            => next(request, state);
        """)]
    // No next delegate.
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, TState state, CancellationToken ct)
            => default;
        """)]
    public void WrongParameterList_IsMissing(string handle)
    {
        var behavior = Discover(handle);

        Assert.True(IsMissing(behavior, SendShape));
        // The count-only overload keeps looking at the type parameters alone.
        Assert.True(behavior.HasValidHandleMethod(3));
    }

    [Theory]
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, TState state, CancellationToken ct,
            Func<TRequest, TState, CancellationToken, ValueTask<TResponse>> next, int attempts = 1)
            => next(request, state, ct);
        """)]
    // Handle may take the state as object: the generated call and the lambda still compile.
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, object state, CancellationToken ct,
            Func<TRequest, TState, CancellationToken, ValueTask<TResponse>> next)
            => next(request, (TState)state, ct);
        """)]
    // Concrete types that are the shape's own: the call binds once they stand in for TState and
    // TRequest.
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, IServiceProvider state, CancellationToken ct,
            Func<TRequest, IServiceProvider, CancellationToken, ValueTask<TResponse>> next)
            => next(request, state, ct);
        """)]
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, TState state, CancellationToken ct,
            Func<TRequest, IServiceProvider, CancellationToken, ValueTask<TResponse>> next)
            => next(request, default!, ct);
        """)]
    [InlineData("""
        public static ValueTask<string> Handle<TRequest, TResponse, TState>(
            Ping request, TState state, CancellationToken ct,
            Func<TRequest, TState, CancellationToken, ValueTask<string>> next)
            => next(default!, state, ct);
        """)]
    public void CompatibleParameterList_IsValid(string handle)
        => Assert.False(IsMissing(Discover(handle, "public class Ping {}"), SendShape));

    [Theory]
    [InlineData("IServiceProvider")]
    [InlineData("ServicesBase")]
    public void BaseOfTheShapesStateType_IsValid(string parameterType)
    {
        var shape = SendShape with
        {
            State = new PipelineState { TypeName = "global::Services", Argument = "_services" },
        };
        var behavior = Discover(
            $$"""
            public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
                TRequest request, {{parameterType}} state, CancellationToken ct,
                Func<TRequest, {{parameterType}}, CancellationToken, ValueTask<TResponse>> next)
                => next(request, state, ct);
            """,
            """
            public class ServicesBase { }
            public sealed class Services : ServicesBase, IServiceProvider
            {
                public object? GetService(Type serviceType) => null;
            }
            """);

        Assert.False(IsMissing(behavior, shape));
    }

    // These do not compile against the shape, and are still not reported: only counts are checked,
    // since the shape names its types as text and a wrong report would break a build that works.
    [Theory]
    // The state is not the second parameter.
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, CancellationToken ct, TState state,
            Func<TRequest, CancellationToken, TState, ValueTask<TResponse>> next)
            => next(request, ct, state);
        """)]
    // The next delegate's parameters do not fit Handle's.
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, TState state, CancellationToken ct,
            Func<TRequest, TState, int, ValueTask<TResponse>> next)
            => next(request, state, 0);
        """)]
    // A concrete state type that is not the shape's.
    [InlineData("""
        public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
            TRequest request, string state, CancellationToken ct,
            Func<TRequest, string, CancellationToken, ValueTask<TResponse>> next)
            => next(request, state, ct);
        """)]
    public void TypeMismatch_IsLeftToTheCompiler(string handle)
        => Assert.False(IsMissing(Discover(handle), SendShape));

    [Fact]
    public void StateThatConvertsNumerically_IsValid()
    {
        var shape = SendShape with
        {
            State = new PipelineState { TypeName = "int", Argument = "_attempts" },
        };
        var behavior = Discover("""
            public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
                TRequest request, long state, CancellationToken ct,
                Func<TRequest, long, CancellationToken, ValueTask<TResponse>> next)
                => next(request, state, ct);
            """);

        Assert.False(IsMissing(behavior, shape));
    }

    [Fact]
    public void ShapeNamingFewerParametersThanHandle_IsValid()
    {
        // Validation checks its synchronous and asynchronous behaviors against one shape that
        // names the model only, so the asynchronous Handle has one parameter more than it names.
        var shape = SendShape with
        {
            TypeArguments = ["TModel"],
            OuterParameterNames = ["instance"],
            LambdaParameterPrefixes = ["r"],
        };
        var behavior = Discover("""
            public static ValueTask<string> Handle<TModel, TState>(
                TModel instance, TState state, CancellationToken ct,
                Func<TModel, TState, CancellationToken, ValueTask<string>> next)
                => next(instance, state, ct);
            """);

        Assert.False(IsMissing(behavior, shape));
    }

    [Fact]
    public void ParameterListChange_ChangesTheInfo()
    {
        // Incremental generators cache on equality, so a fixed parameter list must not compare
        // equal to the broken one.
        var broken = Discover("""
            public static ValueTask<TResponse> Handle<TRequest, TResponse, TState>(
                TRequest request, CancellationToken ct,
                Func<TRequest, CancellationToken, ValueTask<TResponse>> next)
                => next(request, ct);
            """);
        var repaired = Discover(NewHandle);

        Assert.NotEqual(broken, repaired);
        Assert.Equal(repaired, Discover(NewHandle));
        Assert.Equal(repaired.GetHashCode(), Discover(NewHandle).GetHashCode());
    }
}
