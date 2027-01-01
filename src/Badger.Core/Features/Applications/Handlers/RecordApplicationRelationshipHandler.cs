using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Execution;
namespace Badger.Features.Applications.Handlers;

public sealed class RecordApplicationRelationshipHandler(IAggregateExecutor executor,
    IAggregateReader reader, RestrictedApplicationVisibility visibility,
    TimeProvider clock)
    : IRequestHandler<RecordApplicationRelationship, PortiaCreateOutcome<ApplicationRelationshipRegistration>>
{
    public async ValueTask<Result<PortiaCreateOutcome<ApplicationRelationshipRegistration>>> HandleAsync(
        IRequestContext<RecordApplicationRelationship> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.SourceApplicationId == Uuid.Empty ||
            request.TargetApplicationId == Uuid.Empty ||
            request.SourceApplicationId == request.TargetApplicationId ||
            !ApplicationRelationshipIdentity.IsSupported(request.RelationshipType))
            return Result<PortiaCreateOutcome<ApplicationRelationshipRegistration>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The application relationship is invalid."));
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result<PortiaCreateOutcome<ApplicationRelationshipRegistration>>.Failure(new RequestError(
                RequestErrorKind.Unauthorized, "A personal member identity is required."));

        var source = await reader.HydrateApplicationAsync(request.TenantId,
            request.SourceApplicationId, ct).ConfigureAwait(false);
        var target = await reader.HydrateApplicationAsync(request.TenantId,
            request.TargetApplicationId, ct).ConfigureAwait(false);
        if (!source.IsCreated || !target.IsCreated ||
            !await visibility.CanReadApplicationAsync(request.TenantId, userId,
                request.SourceApplicationId, ct).ConfigureAwait(false) ||
            !await visibility.CanReadApplicationAsync(request.TenantId, userId,
                request.TargetApplicationId, ct).ConfigureAwait(false))
            return Result<PortiaCreateOutcome<ApplicationRelationshipRegistration>>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The application was not found."));
        if (source.IsRetired || target.IsRetired)
            return Result<PortiaCreateOutcome<ApplicationRelationshipRegistration>>.Failure(new RequestError(
                RequestErrorKind.Conflict, "Relationships require active applications."));

        var targetAggregate = new DeclaredApplication(request.TenantId, request.SourceApplicationId);
        var currentSource = await reader.HydrateApplicationAsync(request.TenantId,
            request.SourceApplicationId, ct).ConfigureAwait(false);
        var currentTarget = await reader.HydrateApplicationAsync(request.TenantId,
            request.TargetApplicationId, ct).ConfigureAwait(false);
        if (!currentSource.IsCreated || !currentTarget.IsCreated ||
            currentSource.IsRetired || currentTarget.IsRetired)
            return Result<PortiaCreateOutcome<ApplicationRelationshipRegistration>>.Failure(new RequestError(
                RequestErrorKind.Conflict, "The application relationship endpoints changed."));
        if (currentSource.Revision != source.Revision || currentTarget.Revision != target.Revision)
            return Result<PortiaCreateOutcome<ApplicationRelationshipRegistration>>.Failure(new RequestError(
                RequestErrorKind.Conflict, "The application relationship endpoints changed."));
        var created = false;
        var result = await executor.ExecuteAsync(targetAggregate,
            app =>
            {
                created = !app.Relationships.Any(relationship =>
                    relationship.TargetApplicationId == request.TargetApplicationId &&
                    relationship.RelationshipType == request.RelationshipType);
                if (app.CheckPendingImportChanges() is { } importError)
                    return AggregateOutcome.Discard(Result<ApplicationRelationshipRegistration>.Failure(importError));
                return AggregateOutcome.CommitOnSuccess(app.RecordRelationship(
                    request.TargetApplicationId, currentSource.Revision, currentTarget.Revision,
                    request.RelationshipType, RbacIds.Member(request.TenantId, userId),
                    UserIdentityClaims.BdgrzDisplay(context.Actor, userId), clock.GetUtcNow()));
            }, context, ct).ConfigureAwait(false);
        return PortiaCreateOutcomes.From(result, created);
    }
}
