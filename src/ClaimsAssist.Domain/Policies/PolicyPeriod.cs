using ClaimsAssist.Domain.Common;

namespace ClaimsAssist.Domain.Policies;

/// <summary>The cover period, both days included.</summary>
public sealed record PolicyPeriod
{
    public PolicyPeriod(DateOnly start, DateOnly end)
    {
        if (end < start)
        {
            throw new DomainValidationException($"policy period ends ({end:yyyy-MM-dd}) before it starts ({start:yyyy-MM-dd})");
        }
        Start = start;
        End = end;
    }

    public DateOnly Start { get; }

    public DateOnly End { get; }

    public bool Contains(DateOnly day) => day >= Start && day <= End;

    public override string ToString() => $"{Start:yyyy-MM-dd}..{End:yyyy-MM-dd}";
}
