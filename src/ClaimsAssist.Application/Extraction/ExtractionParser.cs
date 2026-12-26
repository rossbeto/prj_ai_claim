using System.Globalization;
using System.Text.Json;
using ClaimsAssist.Domain.Claims;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Application.Extraction;

public static class JsonText
{
    /// <summary>Removes a Markdown code fence (```json … ```) and text around the outermost object.</summary>
    public static string StripFence(string text)
    {
        var t = (text ?? string.Empty).Trim();
        if (t.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewLine = t.IndexOf('\n', StringComparison.Ordinal);
            t = firstNewLine < 0 ? string.Empty : t[(firstNewLine + 1)..];
            var fence = t.LastIndexOf("```", StringComparison.Ordinal);
            if (fence >= 0)
            {
                t = t[..fence];
            }
        }
        var start = t.IndexOf('{', StringComparison.Ordinal);
        var end = t.LastIndexOf('}');
        return start >= 0 && end > start ? t[start..(end + 1)] : t.Trim();
    }
}

/// <summary>Semantic checks the schema can't express. Errors are plain sentences, fed back to the model on retry.</summary>
public static class ExtractionValidator
{
    public const int MaxEvidence = 15;
    public const int MaxQuoteLength = 200;
    public const int MaxSummaryLength = 400;

    /// <summary>Facts that appear verbatim in a source, so their quotes are checked (D-23).</summary>
    public static readonly IReadOnlySet<string> QuotableFields = new HashSet<string>(StringComparer.Ordinal)
    {
        "incidentDate", "incidentLocation", "estimatedAmount", "injuriesReported", "partiesInvolved", "vehicleRegistration", "policeReportNumber",
    };

    /// <summary>Every field a model may cite; quotes for classifications (lossType, currency, summary) are accepted but dropped.</summary>
    public static readonly IReadOnlySet<string> Fields = new HashSet<string>(QuotableFields.Append("lossType").Append("currency").Append("summary"), StringComparer.Ordinal);

    public static IReadOnlyList<string> Validate(ExtractionDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var errors = new List<string>();
        if (dto.IncidentDate is not null && !DateOnly.TryParseExact(dto.IncidentDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            errors.Add($"incidentDate '{dto.IncidentDate}' is not a yyyy-MM-dd date");
        }
        if (!Enum.TryParse<LossType>(dto.LossType, ignoreCase: false, out var lossType) || !Enum.IsDefined(lossType) || int.TryParse(dto.LossType, out _))
        {
            errors.Add($"lossType '{dto.LossType}' is not one of {string.Join(", ", Enum.GetNames<LossType>())}");
        }
        if (dto.EstimatedAmount is < 0)
        {
            errors.Add("estimatedAmount can't be negative");
        }
        if (dto.Currency is not null && (dto.Currency.Length != 3 || !dto.Currency.All(char.IsAsciiLetterUpper)))
        {
            errors.Add($"currency '{dto.Currency}' is not a 3-letter ISO 4217 code like MYR");
        }
        if (string.IsNullOrWhiteSpace(dto.Summary))
        {
            errors.Add("summary is empty");
        }
        else if (dto.Summary.Length > MaxSummaryLength)
        {
            errors.Add($"summary is longer than {MaxSummaryLength} characters");
        }
        if (double.IsNaN(dto.Confidence) || dto.Confidence is < 0 or > 1)
        {
            errors.Add("confidence must be between 0 and 1");
        }
        var evidence = dto.Evidence ?? [];
        if (evidence.Count > MaxEvidence)
        {
            errors.Add($"at most {MaxEvidence} evidence items");
        }
        foreach (var e in evidence.Take(MaxEvidence))
        {
            if (e is null || !Fields.Contains(e.Field ?? string.Empty))
            {
                errors.Add($"evidence field '{e?.Field}' is not one of {string.Join(", ", Fields)}");
            }
            else if (e.Quote?.Length > MaxQuoteLength)
            {
                errors.Add($"evidence quote for {e.Field} is longer than {MaxQuoteLength} characters");
            }
        }
        return errors;
    }
}

public static class ExtractionParser
{
    public static (ExtractionDto? Dto, IReadOnlyList<string> Errors) Parse(string json)
    {
        ExtractionDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<ExtractionDto>(json, ExtractionSchema.ReadOptions);
        }
        catch (JsonException ex)
        {
            return (null, [$"the answer is not valid JSON for the schema ({ex.Message.Split('.')[0]})"]);
        }
        if (dto is null)
        {
            return (null, ["the answer is empty"]);
        }
        dto = dto with { Currency = Currencies.Normalise(dto.Currency) };
        return (dto, ExtractionValidator.Validate(dto));
    }
}

public static class ExtractionMapper
{
    /// <summary>Only call on a DTO that passed <see cref="ExtractionValidator"/>.</summary>
    public static ClaimSuggestion ToSuggestion(ExtractionDto d)
    {
        ArgumentNullException.ThrowIfNull(d);
        return new ClaimSuggestion(
            d.IncidentDate is null ? null : DateOnly.ParseExact(d.IncidentDate, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            Blank(d.IncidentLocation),
            Enum.Parse<LossType>(d.LossType),
            d.EstimatedAmount is { } a ? decimal.Round(a, 2, MidpointRounding.AwayFromZero) : null,
            Blank(d.Currency),
            d.Summary.Trim(),
            d.InjuriesReported,
            Clean(d.PartiesInvolved),
            Blank(d.VehicleRegistration),
            Blank(d.PoliceReportNumber),
            [.. Clean(d.MissingInformation).Where(m => !NamesAFilledField(m, d))],
            Clean(d.FraudIndicators),
            [.. (d.Evidence ?? []).Where(e => ExtractionValidator.QuotableFields.Contains(e.Field) && !string.IsNullOrWhiteSpace(e.Quote)).Select(e => new Evidence(e.Field, e.Quote.Trim()))],
            d.Confidence);
    }

    /// <summary>
    /// A model sometimes lists a field as missing that it filled ("incidentDate" next to a date). The extracted
    /// value wins: such an item is dropped. Anything else in the list is kept.
    /// </summary>
    internal static bool NamesAFilledField(string item, ExtractionDto d)
    {
        var key = new string([.. item.Where(char.IsLetter)]).ToUpperInvariant();
        return key switch
        {
            "INCIDENTDATE" or "DATE" or "DATEOFINCIDENT" or "DATEOFLOSS" => d.IncidentDate is not null,
            "INCIDENTLOCATION" or "LOCATION" or "PLACE" => !string.IsNullOrWhiteSpace(d.IncidentLocation),
            "ESTIMATEDAMOUNT" or "AMOUNT" or "CLAIMAMOUNT" => d.EstimatedAmount is not null,
            "CURRENCY" => !string.IsNullOrWhiteSpace(d.Currency),
            "VEHICLEREGISTRATION" or "REGISTRATION" => !string.IsNullOrWhiteSpace(d.VehicleRegistration),
            "POLICEREPORTNUMBER" or "POLICEREPORT" => !string.IsNullOrWhiteSpace(d.PoliceReportNumber),
            _ => false,
        };
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string[] Clean(IReadOnlyList<string>? items) =>
        [.. (items ?? []).Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim()).Distinct(StringComparer.Ordinal)];
}

/// <summary>Currency names and symbols as people (and models) write them, mapped to ISO 4217.</summary>
public static class Currencies
{
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RM"] = "MYR",
        ["RINGGIT"] = "MYR",
        ["$"] = "USD",
        ["US$"] = "USD",
        ["USD$"] = "USD",
        ["€"] = "EUR",
        ["S$"] = "SGD",
        ["£"] = "GBP",
    };

    public static string? Normalise(string? currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            return null;
        }
        var c = currency.Trim();
        return Aliases.TryGetValue(c, out var iso) ? iso : c.ToUpperInvariant();
    }
}
