using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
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
using Badger.Features.AccessControl.Events;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AdvisorCollaboration.Projections;

/// <summary>
///     A hydrated handoff with its current selection read from verified content. Readers use this instead of the
///     aggregate so no reader reconstructs the selection from the stream itself.
/// </summary>
public sealed class AdvisorHandoffSnapshot(AdvisorHandoff handoff, IReadOnlyList<AdvisorRecordVersion> selection,
    string? purpose, IReadOnlyList<DomainEvent> facts)
{
    /// <summary>The hydrated handoff.</summary>
    public AdvisorHandoff Handoff { get; } = handoff;

    /// <summary>The exact selected versions, in selection order.</summary>
    public IReadOnlyList<AdvisorRecordVersion> Selection { get; } = selection;

    public IReadOnlyList<DomainEvent> Facts { get; } = facts;
    public IReadOnlyList<AdvisorFeedbackAdmitted> Admitted { get; } = [.. facts.OfType<AdvisorFeedbackAdmitted>()];
    public Uuid Id => Handoff.Id;
    public Uuid TenantId => Handoff.TenantId;
    public EventStreamAddress Stream => Handoff.Stream;
    public ulong Version => Handoff.Version;
    public Badger.Features.Proofs.Models.ImmutableContentRef? SelectionManifest => Handoff.SelectionManifest;

    /// <summary>True once the handoff was created.</summary>
    public bool IsCreated => Handoff.IsCreated;

    /// <summary>The program the handoff belongs to.</summary>
    public Uuid ProgramId => Handoff.ProgramId;

    /// <summary>The current status.</summary>
    public string Status => Handoff.Status;

    /// <summary>The logical revision.</summary>
    public long Revision => Handoff.Revision;

    /// <summary>The selection generation.</summary>
    public long Generation => Handoff.Generation;

    /// <summary>The purpose stated at creation.</summary>
    public string? Purpose { get; } = purpose;

    /// <summary>The last day the handoff stays shared.</summary>
    public DateOnly ExpiresOn => Handoff.ExpiresOn;

    /// <summary>Who created the handoff.</summary>
    public ActorReference? CreatedBy => Handoff.CreatedBy;

    /// <summary>When the handoff was created.</summary>
    public DateTimeOffset? CreatedAt => Handoff.CreatedAt;

    /// <summary>When the latest fact was recorded.</summary>
    public DateTimeOffset? UpdatedAt => Handoff.UpdatedAt;

    /// <summary>The ended handoff this selection is compared with.</summary>
    public Uuid? ComparedToHandoffId => Handoff.ComparedToHandoffId;

    /// <summary>True once the handoff was opened for review at least once.</summary>
    public bool WasReadyForReview => Handoff.WasReadyForReview;
}
