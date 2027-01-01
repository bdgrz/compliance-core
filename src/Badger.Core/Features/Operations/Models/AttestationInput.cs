using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Operations.Models;

/// <summary>The performer-supplied content of one attestation version.</summary>
public sealed record AttestationInput(string Result, DateTimeOffset PerformedAt,
    DateOnly? CoveredFrom, DateOnly? CoveredUntil, string? Notes, string? Rationale,
    IReadOnlyList<EvidenceReference> Evidence, OperatingHolder PerformedBy);
