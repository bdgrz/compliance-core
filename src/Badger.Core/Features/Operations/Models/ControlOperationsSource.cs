using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Projections;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Projections;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Controls.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Operations.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Loads the control and operating state an operations request acts on.</summary>
static class ControlOperationsSource
{
    public static async ValueTask<ControlReadSnapshot?> LoadControlAsync(ControlReader controlSources,
        Uuid tenantId, Uuid programId, Uuid controlId, CancellationToken ct)
    {
        var control = await controlSources.ReadAsync(tenantId, programId, controlId, ct)
            .ConfigureAwait(false);
        return control.IsVisible && control.ProgramId == programId ? control : null;
    }

    /// <summary>
    ///     Each visible planned control's current plan and its recorded and expected occurrences
    ///     starting on or before the horizon.
    /// </summary>
    public static async ValueTask<IReadOnlyList<PlannedControlOccurrences>> ReadPlannedAsync(
        ControlReader controlSources, ControlOperationsSnapshot snapshot, Uuid tenantId, Uuid programId,
        DateOnly today, DateOnly horizon, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var planned = new List<PlannedControlOccurrences>();
        foreach (var controlId in snapshot.PlannedControlIds.ToArray())
        {
            if (snapshot.CurrentPlan(controlId) is not { } plan)
                continue;
            var control = await LoadControlAsync(controlSources, tenantId, programId, controlId, ct)
                .ConfigureAwait(false);
            if (control is null)
                continue;
            planned.Add(new PlannedControlOccurrences(controlId, plan,
                control.ApprovedVersion?.Identifier ?? controlId.ToString(),
                snapshot.ReadOccurrences(controlId, OperatingAuthority.VersionWindows(control),
                    today, horizon)));
        }
        return planned;
    }

    /// <summary>The episode of every first-owner operating operation.</summary>
    public const string InitialEpisode = "initial";

    /// <summary>The provenance of a root operating operation on its own owner stream.</summary>
    public static OperationProvenance Provenance(Uuid logicalId, string commandKind, EventStreamAddress owner,
        OperationsActor actor, long expectedRevision, string intentDigest, DateTimeOffset acceptedAt) => new(
        logicalId, logicalId, null, commandKind, ActorReference.ForMember(actor.MemberId, actor.Display), owner,
        InitialEpisode, (ulong)expectedRevision, intentDigest, acceptedAt, owner, owner, owner);

    public static RequestError ControlNotFound() =>
        new(RequestErrorKind.NotFound, "The control was not found.");

    public static RequestError OccurrenceNotFound() =>
        new(RequestErrorKind.NotFound, "The control occurrence was not found.");

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    /// <summary>
    ///     Resolves the performer of record. The owner or backup owner, directly or through a team,
    ///     performs as themselves; a workforce person holder's off-product performance may be
    ///     recorded by such a holder or a program manager, attributing both.
    /// </summary>
    public static async ValueTask<Result<OperatingHolder>> ResolvePerformerAsync(
        OperatingAuthority authority, Uuid tenantId, Uuid programId,
        ControlOperatingPlanView plan, OperationsActor actor, Uuid? personId, CancellationToken ct)
    {
        var holds = await authority.HoldsAsync(tenantId, plan.Owner, actor.MemberId, ct)
                        .ConfigureAwait(false) ||
                    await authority.HoldsAsync(tenantId, plan.BackupOwner, actor.MemberId, ct)
                        .ConfigureAwait(false);
        if (personId is { } person)
        {
            var personHolder = new OperatingHolder(OperatingAuthority.PersonHolder, person);
            if (plan.Owner != personHolder && plan.BackupOwner != personHolder)
                return Result<OperatingHolder>.Failure(new RequestError(RequestErrorKind.Validation,
                    "The performer person must hold the control's owner or backup owner responsibility."));
            return holds || await authority.ManagesProgramAsync(tenantId, actor, programId, ct)
                .ConfigureAwait(false)
                ? Result<OperatingHolder>.Success(personHolder)
                : Result<OperatingHolder>.Failure(new RequestError(RequestErrorKind.Forbidden,
                    "Only an operating holder or a program manager may record a person's performance."));
        }
        return holds
            ? Result<OperatingHolder>.Success(new OperatingHolder(OperatingAuthority.MemberHolder,
                actor.MemberId))
            : Result<OperatingHolder>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the control owner or backup owner may perform and attest to this occurrence."));
    }
}
