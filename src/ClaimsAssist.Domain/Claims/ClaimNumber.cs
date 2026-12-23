using System.Globalization;
using System.Text.RegularExpressions;
using ClaimsAssist.Domain.Common;

namespace ClaimsAssist.Domain.Claims;

/// <summary>The human-facing claim number, e.g. <c>CLM-2026-000042</c>.</summary>
public sealed partial record ClaimNumber
{
    private ClaimNumber(string value) => Value = value;

    public string Value { get; }

    public static ClaimNumber Next(int year, long sequence)
    {
        if (year is < 2000 or > 9999 || sequence is < 1 or > 999_999)
        {
            throw new DomainValidationException($"can't make a claim number from year {year} and sequence {sequence}");
        }
        return new ClaimNumber(string.Create(CultureInfo.InvariantCulture, $"CLM-{year}-{sequence:000000}"));
    }

    public static ClaimNumber Parse(string value) =>
        Pattern().IsMatch(value) ? new ClaimNumber(value) : throw new DomainValidationException($"'{value}' is not a claim number");

    public override string ToString() => Value;

    [GeneratedRegex(@"^CLM-\d{4}-\d{6}$")]
    private static partial Regex Pattern();
}
