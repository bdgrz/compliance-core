using Cntryl.Portia;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Remediation.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Remediation.Services;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Readers;
namespace Badger.Features.Remediation.Handlers;

/// <summary>
///     Reopens a closed finding. The finding advances to the next generation and keeps every admitted action, so an
///     earlier closure can never close the new generation. The frozen first response is the complete finding view after
///     the reopening.
/// </summary>
public sealed class ReopenFindingHandler(NativeOperationExecutor operations, IAggregateReader reader, FindingReader findings,
    IPermissionAuthorizer permissions, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<ReopenFinding, FindingView>
{
    public async ValueTask<Result<FindingView>> HandleAsync(IRequestContext<ReopenFinding> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.FindingId == Uuid.Empty || request.ExpectedRevision < 0)
            return Result<FindingView>.Failure(new RequestError(RequestErrorKind.Validation,
                "A reopening requires a command id and a non-negative expected revision."));
        var now = clock.GetUtcNow();
        var acting = await FindingActors.RequireCurrentAsync(context.Actor, request.TenantId, reader, now, ct).ConfigureAwait(false);
        if (!acting.IsSuccess)
            return Result<FindingView>.Failure(acting.Error!);
        var actor = acting.Value;
        if (!await permissions.IsAllowedAsync(request.TenantId, actor.UserId, actor.MemberId,
                FindingClosurePermissions.Reopen, ct).ConfigureAwait(false))
            return Result<FindingView>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only a Compliance Lead may reopen a finding."));
        var actorReference = ActorReference.ForMember(actor.MemberId, actor.Display);
        var snapshot = new FindingAggregate(request.TenantId, request.ProgramId,
            request.FindingId, request.CommandId);
        var provenance = FindingContent.Provenance(request.CommandId, "ReopenFinding", snapshot.Stream, actorReference,
            (ulong)request.ExpectedRevision, FindingCommands.Digest(request), now) with
        { FirstOwner = snapshot.Stream };
        var binding = AcceptedOperationBinding.Of(provenance);

        FirstResponseDescriptor? response = null;
        ImmutableContentRef? result = null;
        async ValueTask<Result<FirstResponseDescriptor>> PrepareAsync(FindingAggregate owner, CancellationToken token)
        {
            var prepared = owner.PrepareReopen(request.ExpectedRevision);
            if (!prepared.IsSuccess)
                return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            if (!FindingRules.IsBoundedText(request.Reason, FindingRules.MaximumTextLength))
                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Validation,
                    "Reopening a finding requires a reason."));
            var current = await findings.ComposeAsync(owner, now, token).ConfigureAwait(false);
            (response, result) = await FindingContent.FreezeAsync(content, request.TenantId, FindingContent.ViewSchema,
                FindingViews.WithReopen(current!, request.Reason.Trim(), owner.Revision + 1, actorReference, now, now),
                token).ConfigureAwait(false);
            return Result<FirstResponseDescriptor>.Success(response!);
        }

        var outcome = await operations.ExecuteAsync(new NativeOperation<FindingAggregate>(binding,
            () => new FindingAggregate(request.TenantId, request.ProgramId, request.FindingId, request.CommandId),
            finding => finding.Acceptance,
            PrepareAsync,
            (FindingAggregate finding, ImmutableContentRef frozen) => finding.Reopen(provenance, request.Reason.Trim(),
                actorReference, now, frozen, result!)), context, ct).ConfigureAwait(false);
        return await FindingContent.ResponseAsync<FindingView>(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }
}
