using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.Retention.Models;

/// <summary>Approval, delivery, and revocation history for one external disclosure.</summary>
public sealed record ArtifactDisclosureView(
    Uuid TenantId,
    Uuid DisclosureId,
    Uuid ArtifactId,
    ArtifactRetentionSource Source,
    long ContentLength,
    string HandlingClass,
    long HandlingPolicyRevision,
    ulong ApprovedSourcePosition,
    string Recipient,
    string Purpose,
    string Rationale,
    ActorReference ApprovedBy,
    DateTimeOffset ApprovedAt,
    string Status,
    long Revision,
    ArtifactDisclosureDeliveryView? Delivery,
    ActorReference? RevokedBy,
    string? RevocationRationale,
    DateTimeOffset? RevokedAt,
    bool DownloadedCopiesRecallable);
