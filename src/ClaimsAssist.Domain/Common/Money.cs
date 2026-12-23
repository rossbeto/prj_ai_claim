namespace ClaimsAssist.Domain.Common;

/// <summary>An amount in a currency (ISO 4217). Decimal only: no floating point for money.</summary>
public readonly record struct Money(decimal Amount, string Currency)
{
    public static Money Of(decimal amount, string currency)
    {
        if (amount < 0)
        {
            throw new DomainValidationException("an amount can't be negative");
        }
        if (currency is not { Length: 3 } || !currency.All(char.IsAsciiLetterUpper))
        {
            throw new DomainValidationException($"'{currency}' is not an ISO 4217 currency code");
        }
        return new Money(decimal.Round(amount, 2, MidpointRounding.AwayFromZero), currency);
    }

    public override string ToString() => $"{Currency} {Amount:0.00}";
}
