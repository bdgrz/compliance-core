using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Queries;
using Badger.Features.Applications.Readers;
namespace Badger.Features.Applications.Handlers;

/// <summary>Reads the effective scope decision and its retained history from the source stream.</summary>
public sealed class GetAccessReviewScopeHandler(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content,
    TimeProvider clock, RestrictedApplicationVisibility visibility)
    : IRequestHandler<GetAccessReviewScope, AccessReviewScopeView>
{
    public async ValueTask<Result<AccessReviewScopeView>> HandleAsync(
        IRequestContext<GetAccessReviewScope> context, CancellationToken ct)
    {
        var request = context.Request;
        var instance = await ScopedSystemInstanceSource.FindAsync(reader, events,
            request.TenantId, request.ApplicationId, request.SystemInstanceId, ct)
            .ConfigureAwait(false);
        if (instance is null)
            return Result<AccessReviewScopeView>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The system instance was not found."));
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        if (!await visibility.CanReadSystemInstanceAsync(request.TenantId, userId,
                request.ApplicationId, request.SystemInstanceId, ct).ConfigureAwait(false))
            return Result<AccessReviewScopeView>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The system instance was not found."));
        try
        {
            var decisions = await AccessReviewScopeReader.ReadAsync(reader, events, content, request.TenantId,
                request.ApplicationId, request.SystemInstanceId, ct).ConfigureAwait(false);
            return Result<AccessReviewScopeView>.Success(AccessReviewScopeReader.View(request.TenantId,
                request.ApplicationId, request.SystemInstanceId, decisions, request.AsOf ?? clock.GetUtcNow()));
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<AccessReviewScopeView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact scope decision source cannot be verified.", error is ImmutableContentUnavailableException));
        }
    }
}
