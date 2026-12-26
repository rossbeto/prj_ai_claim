using System.ComponentModel.DataAnnotations;

namespace ClaimsAssist.Infrastructure.Processing;

/// <summary>Config section <c>Processing</c>.</summary>
public sealed class ProcessingOptions
{
    /// <summary>Run the background worker in this process (off in API tests).</summary>
    public bool Enabled { get; set; } = true;

    [Range(1, 300)] public int PollSeconds { get; set; } = 5;

    /// <summary>How long a claim stays leased before another worker may take it over (longer than one model call).</summary>
    [Range(30, 3600)] public int LeaseSeconds { get; set; } = 600;

    [Range(1, 10)] public int MaxAttempts { get; set; } = 3;

    [Range(1, 600)] public int MaxBackoffSeconds { get; set; } = 60;
}

/// <summary>Config section <c>Triage</c>.</summary>
public sealed class TriageOptions
{
    [Range(0.0, 1.0)] public double MinConfidence { get; set; } = 0.7;

    [Range(0, 10_000_000)] public decimal FastTrackMaxAmount { get; set; } = 5_000m;

    [Range(0, 3650)] public int LateReportingDays { get; set; } = 30;
}
