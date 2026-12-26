using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClaimsAssist.Application.Extraction;
using ClaimsAssist.Application.Ports;
using ClaimsAssist.Domain.Policies;

namespace ClaimsAssist.Infrastructure.Ai;

/// <summary>
/// Deterministic stand-in for a model (CI, e2e, UI work): regexes over the prompt's narrative and documents.
/// Its quotes are the matched text, so evidence is always found. Always visible as provider "fake" (rule 6).
/// </summary>
internal sealed partial class FakeLlmJsonClient(FakeOptions options) : ILlmJsonClient
{
    public const string ModelName = "fake-rules-v1";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Provider => AiProviders.Fake;

    public string Model => ModelName;

    public bool IsLocal => true;

    public Task<bool> IsReachableAsync(CancellationToken ct) => Task.FromResult(true);

    public async Task<LlmRawResult> CompleteJsonAsync(LlmRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (options.DelayMs > 0)
        {
            await Task.Delay(options.DelayMs, ct);
        }
        var user = request.Messages.FirstOrDefault(m => m.Role == LlmRole.User)?.Content ?? string.Empty;
        var text = JsonSerializer.Serialize(Extract(user), Json);
        return new LlmRawResult(text, ModelName, (request.System.Length + user.Length) / 4, text.Length / 4,
            TimeSpan.FromMilliseconds(options.DelayMs));
    }

    internal static ExtractionDto Extract(string userMessage)
    {
        var product = ProductPattern().Match(userMessage) is { Success: true } p
            ? Enum.Parse<Product>(p.Groups[1].Value, ignoreCase: true)
            : Product.Motor;
        var body = PolicyLine().Replace(userMessage, string.Empty);
        var evidence = new List<EvidenceDto>();
        var missing = new List<string>();

        string? incidentDate = null;
        if (DatePattern().Match(body) is { Success: true } d && TryDate(d, out var date))
        {
            incidentDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            evidence.Add(new EvidenceDto("incidentDate", d.Value));
        }
        else
        {
            missing.Add("incident date");
        }

        decimal? amount = null;
        string? currency = null;
        var amounts = AmountPattern().Matches(body);
        var total = body.Split('\n').Where(l => l.Contains("total", StringComparison.OrdinalIgnoreCase))
            .Select(l => AmountPattern().Matches(l).LastOrDefault()).FirstOrDefault(m => m is not null);
        var chosen = total ?? amounts.OrderByDescending(Amount).FirstOrDefault();
        if (chosen is not null)
        {
            amount = Amount(chosen);
            currency = chosen.Groups[1].Value is "RM" or "MYR" ? "MYR" : chosen.Groups[1].Value;
            evidence.Add(new EvidenceDto("estimatedAmount", chosen.Value));
        }
        else
        {
            missing.Add("estimated amount");
        }

        var (lossType, keyword) = LossTypeOf(product, body);
        if (keyword is not null)
        {
            evidence.Add(new EvidenceDto("lossType", keyword));
        }

        var injury = InjuryPattern().Match(body);
        if (injury.Success)
        {
            evidence.Add(new EvidenceDto("injuriesReported", injury.Value));
        }
        var location = LocationPattern().Match(body) is { Success: true } loc ? loc.Groups[1].Value : null;
        if (location is not null)
        {
            evidence.Add(new EvidenceDto("incidentLocation", location));
        }
        var vehicle = VehiclePattern().Match(body) is { Success: true } v ? v.Groups[1].Value : null;
        if (vehicle is not null)
        {
            evidence.Add(new EvidenceDto("vehicleRegistration", vehicle));
        }
        var police = PolicePattern().Match(body) is { Success: true } pr ? pr.Groups[1].Value : null;
        if (police is not null)
        {
            evidence.Add(new EvidenceDto("policeReportNumber", police));
        }

        var complete = incidentDate is not null && amount is not null && keyword is not null;
        return new ExtractionDto(
            incidentDate, location, lossType.ToString(), amount, currency,
            $"Synthetic summary from the fake provider: a {lossType} claim.",
            injury.Success, [], vehicle, police, missing, [], evidence, complete ? 0.9 : 0.5);
    }

    private static (LossType Type, string? Keyword) LossTypeOf(Product product, string body)
    {
        (LossType, Regex)[] rules = product switch
        {
            Product.Motor => [(LossType.MotorTheft, Stolen()), (LossType.MotorWindscreen, Windscreen()), (LossType.MotorCollision, Collision())],
            Product.Home => [(LossType.PropertyWater, Water()), (LossType.PropertyFire, Fire()), (LossType.PropertyTheft, Stolen())],
            _ => [(LossType.TravelBaggage, Baggage()), (LossType.TravelMedical, InjuryPattern()), (LossType.TravelCancellation, Cancelled())],
        };
        foreach (var (type, pattern) in rules)
        {
            if (pattern.Match(body) is { Success: true } m)
            {
                return (type, m.Value);
            }
        }
        return (LossType.Other, null);
    }

    private static decimal Amount(Match m) => decimal.Parse(m.Groups[2].Value.Replace(",", "", StringComparison.Ordinal), CultureInfo.InvariantCulture);

    private static bool TryDate(Match m, out DateOnly date) =>
        m.Groups["iso"].Success
            ? DateOnly.TryParseExact(m.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
            : DateOnly.TryParseExact(m.Value, "d MMMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    [GeneratedRegex(@"<policy product=""(\w+)""")]
    private static partial Regex ProductPattern();

    [GeneratedRegex(@"<policy [^>]*/>\n?")]
    private static partial Regex PolicyLine();

    [GeneratedRegex(@"(?<iso>\b20\d\d-\d\d-\d\d\b)|\b\d{1,2} (?:January|February|March|April|May|June|July|August|September|October|November|December) 20\d\d\b")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"\b(RM|MYR|EUR|USD) ?(\d{1,3}(?:,\d{3})*(?:\.\d{1,2})?)")]
    private static partial Regex AmountPattern();

    [GeneratedRegex(@"\b(?:hospital|injur\w*|ambulance)\b", RegexOptions.IgnoreCase)]
    private static partial Regex InjuryPattern();

    [GeneratedRegex(@"\b(?:on|in|at) (Jalan [A-Z][a-z]+(?:, [A-Z][a-z]+(?: [A-Z][a-z]+)?)?|Petaling Jaya|Penang|Kuala Lumpur|Johor Bahru)\b")]
    private static partial Regex LocationPattern();

    [GeneratedRegex(@"(?:car is|[Rr]egistration:) ([A-Z]{1,3} \d{1,4})\b")]
    private static partial Regex VehiclePattern();

    [GeneratedRegex(@"\b[Rr]eport no\. ([A-Z0-9/-]+)")]
    private static partial Regex PolicePattern();

    [GeneratedRegex(@"\b(?:stolen|theft|broke into)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Stolen();

    [GeneratedRegex(@"\bwindscreen\b", RegexOptions.IgnoreCase)]
    private static partial Regex Windscreen();

    [GeneratedRegex(@"\b(?:rear-ended|collision|hit the \w+(?: side)?|crashed)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Collision();

    [GeneratedRegex(@"\b(?:burst pipe|pipe burst|water pipe burst|flood\w*|leak\w*|pipe)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Water();

    [GeneratedRegex(@"\b(?:fire|smoke)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Fire();

    [GeneratedRegex(@"\b(?:baggage|luggage|checked bag)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Baggage();

    [GeneratedRegex(@"\bcancel\w*\b", RegexOptions.IgnoreCase)]
    private static partial Regex Cancelled();
}
