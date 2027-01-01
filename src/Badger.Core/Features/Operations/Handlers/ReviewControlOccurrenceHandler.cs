using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Controls.Readers;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Readers;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Operations.Handlers;

/// <summary>
///     Records the reviewer's own independent decision; HTTP-only. Only the plan's reviewer or a
///     program manager may review, and never the performer or recorder without a waiver.
/// </summary>
public sealed class ReviewControlOccurrenceHandler(NativeOperationExecutor operations,
    ControlOperationsReader operatingReader, IAggregateReader reader, ControlReader controlSources, OperatingAuthority authority,
    IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<ReviewControlOccurrence, ControlOccurrenceView>
{
    public ValueTask<Result<ControlOccurrenceView>> HandleAsync(
        IRequestContext<ReviewControlOccurrence> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<ControlOccurrenceView>> HandleCoreAsync(
        IRequestContext<ReviewControlOccurrence> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return Result<ControlOccurrenceView>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Occurrence proofs require personal HTTP submission."));
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.ExpectedRevision < 0)
            return Result<ControlOccurrenceView>.Failure(new RequestError(RequestErrorKind.Validation,
                "A review requires a command id and a non-negative expected revision."));
        var now = clock.GetUtcNow();
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        return await OccurrenceProofs.ReviewAsync(operations, content, context, request,
            AuthoredIntentDigest.Compute(request), actor, async token =>
            {
                var today = DateOnly.FromDateTime(now.UtcDateTime);
                var control = await ControlOperationsSource.LoadControlAsync(controlSources, request.TenantId, request.ProgramId,
                    request.ControlId, token).ConfigureAwait(false);
                if (control is null)
                    return Result<PreparedOccurrenceReview>.Failure(ControlOperationsSource.ControlNotFound());
                var windows = OperatingAuthority.VersionWindows(control);
                var snapshot = await operatingReader.ReadOccurrenceAsync(request.TenantId, request.ProgramId,
                    request.ControlId, request.OccurrenceId, token).ConfigureAwait(false);
                if (snapshot.ReadOccurrence(request.ControlId, request.OccurrenceId, windows, today) is not { } occurrence ||
                    snapshot.FindPlan(request.ControlId, occurrence.PlanVersionId) is not { } plan)
                    return Result<PreparedOccurrenceReview>.Failure(ControlOperationsSource.OccurrenceNotFound());
                var reviewer = (snapshot.CurrentPlan(request.ControlId) ?? plan).ReviewerMemberId;
                if (actor.MemberId != reviewer && !await authority.ManagesProgramAsync(request.TenantId, actor,
                        request.ProgramId, token).ConfigureAwait(false))
                    return Result<PreparedOccurrenceReview>.Failure(new RequestError(RequestErrorKind.Forbidden,
                        "Only the assigned reviewer or a program manager may review this occurrence."));
                SeparationOfDutiesWaiver? waiver = null;
                if (request.SeparationOfDutiesWaiverId is { } waiverId)
                    waiver = await reader.HydrateAsync(new SeparationOfDutiesWaiver(request.TenantId, waiverId), token)
                        .ConfigureAwait(false);
                return Result<PreparedOccurrenceReview>.Success(new PreparedOccurrenceReview(occurrence, waiver));
            }, now, ct).ConfigureAwait(false);
    }
}
