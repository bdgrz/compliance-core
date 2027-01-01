using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;
using Badger.Features.AuditPackages.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
using Badger.Features.Examinations.Readers;
using Badger.Features.Operations.Readers;
namespace Badger.Features.Examinations.Handlers;

/// <summary>Records an immutable management decision after resolving its exact examination sources.</summary>
public sealed class RecordManagementExaminationReviewHandler(IAggregateExecutor executor,
    IAggregateReader reader, AuditPackageReader packages, TypeIIPeriodReader periods, ManagementExecutiveAuthority executiveAuthority, TimeProvider clock, ExaminationEngagementReader examinations)
    : IRequestHandler<RecordManagementExaminationReview>
{
    public ValueTask<Result> HandleAsync(
        IRequestContext<RecordManagementExaminationReview> context, CancellationToken ct) =>
        ExaminationSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result> HandleCoreAsync(
        IRequestContext<RecordManagementExaminationReview> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!ExaminationCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var memberId, out var display) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Failure(RequestErrorKind.Forbidden,
                "An examination review requires a personal management actor.");
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.ExaminationId == Uuid.Empty || request.SignOffId == Uuid.Empty ||
            request.Content is null || request.Content.ExaminationId != request.ExaminationId)
            return Failure(RequestErrorKind.Validation,
                "An examination review requires matching examination and sign-off identities with complete content.");

        var role = await executiveAuthority.ResolveSignerRoleAsync(request.TenantId,
            request.ProgramId, userId, memberId, request.Content.Approvers, ct)
            .ConfigureAwait(false);
        if (role is null)
            return Failure(RequestErrorKind.Forbidden,
                "An examination review requires one current program grant matching the actor's named CEO or CISO role.");

        var aggregateId = new ExaminationSignOff(request.TenantId, request.ProgramId,
            request.SignOffId);
        var existing = await reader.HydrateAsync(aggregateId, ct).ConfigureAwait(false);
        if (existing.Current is { } prior)
            return await executor.ExecuteAsync(aggregateId, aggregate =>
                    CommandFailureRequestAdapter.ToOutcome(aggregate.SignOff(request.Content,
                        memberId, role, display, prior.SignedOffAt)), context, ct)
                .ConfigureAwait(false);

        var sources = await ExaminationSignOffSourceValidator.ValidateAsync(reader, packages, periods, examinations,
            request.TenantId, request.ProgramId, request.Content, ct).ConfigureAwait(false);
        if (!sources.IsSuccess)
            return Result.Failure(sources.Error!);

        var signedOffAt = clock.GetUtcNow();
        if (signedOffAt == default || signedOffAt < sources.Value)
            return Failure(RequestErrorKind.Conflict,
                "The management review cannot precede its latest delivered or approved source record.");

        return await executor.ExecuteAsync(aggregateId, aggregate =>
                CommandFailureRequestAdapter.ToOutcome(aggregate.SignOff(request.Content,
                    memberId, role, display, signedOffAt)), context, ct)
            .ConfigureAwait(false);
    }

    static Result Failure(RequestErrorKind kind, string message) =>
        Result.Failure(new RequestError(kind, message));
}
