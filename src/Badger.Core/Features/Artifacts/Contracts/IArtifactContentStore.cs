using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Artifacts.Contracts;

/// <summary>
/// Vendor-neutral, tenant-scoped immutable content storage. Adapters never deduplicate across tenants. Retention,
/// hold, disposition, and quarantine policy live in product records; this port only exposes their storage hooks.
/// </summary>
public interface IArtifactContentStore
{
    /// <summary>
    /// Stores content under its digest unless verified identical content already exists. A stored object that fails
    /// verification is replaced by the verified upload.
    /// </summary>
    ValueTask<ArtifactContentWrite> StoreIfAbsentAsync(Uuid tenantId, Stream content,
        CancellationToken ct = default);

    /// <summary>
    /// Opens available content only after its digest and length verify. Returns null when the tenant has no such
    /// available content, including content in quarantine.
    /// </summary>
    ValueTask<Stream?> OpenVerifiedAsync(ArtifactContentReference content, CancellationToken ct = default);

    /// <summary>
    /// Issues a short-lived delivery location for available content. The caller must already have authorized the
    /// actor for the owning record. Returns null when the tenant has no such available content.
    /// </summary>
    ValueTask<ArtifactDelivery?> IssueDeliveryAsync(ArtifactContentReference content, TimeSpan lifetime,
        CancellationToken ct = default);

    /// <summary>
    /// Storage-level hold hook. Content with any active hold cannot be deleted. Returns false when the tenant has no
    /// such content.
    /// </summary>
    ValueTask<bool> PlaceHoldAsync(ArtifactContentReference content, Uuid holdId, CancellationToken ct = default);

    /// <summary>Removes one hold. Returns false when that hold was not active.</summary>
    ValueTask<bool> RemoveHoldAsync(ArtifactContentReference content, Uuid holdId, CancellationToken ct = default);

    /// <summary>
    /// Storage-level quarantine hook. Quarantined content is withheld from ordinary reads and delivery. Returns false
    /// when the tenant has no such available content.
    /// </summary>
    ValueTask<bool> QuarantineAsync(ArtifactContentReference content, CancellationToken ct = default);

    /// <summary>Returns quarantined content to availability. Returns false when it is not in quarantine.</summary>
    ValueTask<bool> ReleaseQuarantineAsync(ArtifactContentReference content, CancellationToken ct = default);

    /// <summary>
    /// Opens quarantined content for an authorized release or disposal review. Returns null when it is not in
    /// quarantine.
    /// </summary>
    ValueTask<Stream?> OpenQuarantinedAsync(ArtifactContentReference content, CancellationToken ct = default);

    /// <summary>
    /// Storage-level disposition hook. The application calls it only after its retention rules and disposition
    /// approval permit deletion. The store refuses deletion while any hold is active.
    /// </summary>
    ValueTask<ArtifactDeletionResult> DeleteAsync(ArtifactContentReference content, CancellationToken ct = default);
}
