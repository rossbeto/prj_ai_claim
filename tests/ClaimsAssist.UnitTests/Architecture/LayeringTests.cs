using System.Reflection;
using NetArchTest.Rules;

namespace ClaimsAssist.UnitTests.Architecture;

/// <summary>Masterplan §6.1: dependencies point inwards (Api → Infrastructure → Application → Domain).</summary>
public class LayeringTests
{
    private static readonly string[] Frameworks =
    [
        "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Npgsql", "MongoDB",
        "Microsoft.Extensions.AI", "OllamaSharp", "OpenAI", "System.Net.Http",
    ];

    private static readonly Assembly Domain = typeof(ClaimsAssist.Domain.AssemblyMarker).Assembly;
    private static readonly Assembly Application = typeof(ClaimsAssist.Application.AssemblyMarker).Assembly;
    private static readonly Assembly Infrastructure = typeof(ClaimsAssist.Infrastructure.AssemblyMarker).Assembly;

    [Fact]
    public void Domain_depends_on_nothing_but_the_BCL() =>
        AssertOk(Types.InAssembly(Domain).ShouldNot().HaveDependencyOnAny(
            [.. Frameworks, "Microsoft.Extensions", "ClaimsAssist.Application", "ClaimsAssist.Infrastructure", "ClaimsAssist.Api"]));

    [Fact]
    public void Application_does_not_know_infrastructure_api_or_frameworks() =>
        AssertOk(Types.InAssembly(Application).ShouldNot().HaveDependencyOnAny(
            [.. Frameworks, "ClaimsAssist.Infrastructure", "ClaimsAssist.Api"]));

    [Fact]
    public void Infrastructure_does_not_reference_AspNetCore_or_the_api() =>
        AssertOk(Types.InAssembly(Infrastructure).ShouldNot().HaveDependencyOnAny("Microsoft.AspNetCore", "ClaimsAssist.Api"));

    private static void AssertOk(ConditionList rule)
    {
        var result = rule.GetResult();
        Assert.True(result.IsSuccessful,
            "Offending types: " + string.Join(", ", result.FailingTypes?.Select(t => t.FullName) ?? []));
    }
}
