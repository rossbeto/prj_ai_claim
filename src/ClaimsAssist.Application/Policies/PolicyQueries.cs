using ClaimsAssist.Application.Common;
using ClaimsAssist.Application.Ports;

namespace ClaimsAssist.Application.Policies;

public sealed class FindPolicies(IPolicyRepository policies)
{
    public const int MaxResults = 10;

    public Task<IReadOnlyList<PolicyDto>> HandleAsync(string? search, CancellationToken ct) =>
        policies.SearchAsync((search ?? string.Empty).Trim(), MaxResults, ct);
}

public sealed class GetPolicy(IPolicyRepository policies)
{
    public async Task<PolicyDto> HandleAsync(string number, CancellationToken ct) =>
        PolicyDto.From(await policies.GetByNumberAsync(number, ct) ?? throw new NotFoundException("policy", number));
}
