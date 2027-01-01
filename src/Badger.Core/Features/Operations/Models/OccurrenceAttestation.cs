using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Controls.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Operations.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Resolves the occurrence, its plan, and the performer of record before an attestation.</summary>
static class OccurrenceAttestation
{
    public static async ValueTask<Result<PreparedOccurrenceProof>> PrepareAsync(ControlReader controlSources,
        ControlOperationsReader operations, OperatingAuthority authority, Uuid tenantId, Uuid programId,
        Uuid controlId, Uuid occurrenceId, Uuid? personId, ClaimsPrincipal principal, DateTimeOffset now,
        CancellationToken ct)
    {
        var control = await ControlOperationsSource.LoadControlAsync(controlSources, tenantId, programId, controlId, ct)
            .ConfigureAwait(false);
        if (control is null)
            return Failure(ControlOperationsSource.ControlNotFound());
        var windows = OperatingAuthority.VersionWindows(control);
        var snapshot = await operations.ReadOccurrenceAsync(tenantId, programId, controlId, occurrenceId, ct)
            .ConfigureAwait(false);
        if (snapshot.ReadOccurrence(controlId, occurrenceId, windows, DateOnly.FromDateTime(now.UtcDateTime)) is not
            { } occurrence || snapshot.FindPlan(controlId, occurrence.PlanVersionId) is not { } plan)
            return Failure(ControlOperationsSource.OccurrenceNotFound());
        // Ownership is evaluated against the plan now in force, so reassignment moves who may act.
        var governing = snapshot.CurrentPlan(controlId) ?? plan;
        var actor = OperationsActor.From(principal, tenantId);
        var performer = await ControlOperationsSource.ResolvePerformerAsync(authority, tenantId, programId, governing,
            actor, personId, ct).ConfigureAwait(false);
        return performer.IsSuccess
            ? Result<PreparedOccurrenceProof>.Success(new PreparedOccurrenceProof(actor, performer.Value, windows,
                snapshot, occurrence, plan))
            : Failure(performer.Error!);
    }

    static Result<PreparedOccurrenceProof> Failure(RequestError error) =>
        Result<PreparedOccurrenceProof>.Failure(error);
}
