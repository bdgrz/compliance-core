using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Applications.Models;

/// <summary>Metadata about an evidence artifact linked to a control affecting an application.</summary>
public sealed record ApplicationEvidenceSourceReferenceView(Uuid TenantId, Uuid ProgramId,
    Uuid EvidenceSupportId, Uuid ControlId, string SupportedRecordType,
    long SupportedRecordRevision, Uuid ArtifactId, long ArtifactRevision,
    DateOnly PeriodStart, DateOnly PeriodEnd, string Purpose)
{
    /// <summary>The authoritative current status, enriched after exact artifact discovery is authorized.</summary>
    public EvidenceSupportStatusView? SupportStatus { get; init; }
}
