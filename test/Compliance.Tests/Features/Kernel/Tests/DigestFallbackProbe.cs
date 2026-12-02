namespace Bdgrz.Compliance.Tests.Features.Kernel.Tests;

internal sealed record DigestFallbackProbe(string DisplayName, DateTimeOffset OccurredAt, decimal Amount,
    IReadOnlyList<DigestFallbackEntry> Entries, string? OptionalNote);
