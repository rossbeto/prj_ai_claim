using ClaimsAssist.Application.Policies;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Application.Ports;

public interface IPolicyRepository
{
    Task<Policy?> GetByNumberAsync(string number, CancellationToken ct);

    Task<Policy?> GetAsync(Guid id, CancellationToken ct);

    /// <summary>Policies whose number or holder name starts with <paramref name="search"/> (case-insensitive).</summary>
    Task<IReadOnlyList<PolicyDto>> SearchAsync(string search, int limit, CancellationToken ct);
}
