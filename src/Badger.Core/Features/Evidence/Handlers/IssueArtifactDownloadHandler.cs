using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Contracts;
using Badger.Features.Artifacts.Models;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Evidence.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Evidence.Handlers;

sealed class IssueArtifactDownloadHandler(EvidenceArtifactDownloadAccess access,
    EvidenceArtifactMetadataRead metadata, IArtifactContentStore store,
    IAggregateExecutor executor, TimeProvider clock)
    : IRequestHandler<IssueArtifactDownload, EvidenceArtifactDownloadLink>
{
    public async ValueTask<Result<EvidenceArtifactDownloadLink>> HandleAsync(
        IRequestContext<IssueArtifactDownload> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!PersonalHttpActor(context.Actor, context.Invocation, request.TenantId, out var actor))
            return Result<EvidenceArtifactDownloadLink>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Artifact downloads require a personal HTTP request."));
        var purpose = request.Purpose?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(purpose) || purpose.Length > EvidenceRules.MaximumTextLength)
            return Result<EvidenceArtifactDownloadLink>.Failure(new RequestError(RequestErrorKind.Validation,
                "A bounded download purpose is required."));

        var allowed = await access.RequireAsync(context, request.TenantId, request.ArtifactId,
            request.ProgramId, request.AdvisorHandoffId, request.SelectedSource, ct)
            .ConfigureAwait(false);
        if (!allowed.IsSuccess)
            return Result<EvidenceArtifactDownloadLink>.Failure(allowed.Error);
        var captured = await metadata.GetCapturedAsync(request.TenantId, request.ArtifactId, ct)
            .ConfigureAwait(false);
        if (!captured.IsSuccess)
            return Result<EvidenceArtifactDownloadLink>.Failure(captured.Error);
        var source = captured.Value;
        if (source.Metadata.State != EvidenceArtifactStates.Available ||
            source.AvailabilityRecordedAt is not { } availableAt || availableAt > clock.GetUtcNow())
            return Result<EvidenceArtifactDownloadLink>.Failure(new RequestError(RequestErrorKind.Conflict,
                "Only currently available inspected evidence can be downloaded."));
        if (source.Metadata.SourcePosition > long.MaxValue)
            return Result<EvidenceArtifactDownloadLink>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The evidence artifact revision cannot be represented safely."));

        var content = new ArtifactContentReference(request.TenantId, source.Metadata.ContentSha256,
            source.Metadata.ContentLength);
        var delivery = await store.IssueDeliveryAsync(content, ArtifactContentLimits.MaxDeliveryLifetime, ct)
            .ConfigureAwait(false);
        if (delivery is null || !delivery.Location.IsAbsoluteUri ||
            delivery.Location.Scheme != Uri.UriSchemeHttps &&
            !(delivery.Location.Scheme == "urn" &&
              delivery.Location.OriginalString.StartsWith("urn:bdgrz:artifact-delivery:", StringComparison.Ordinal)) ||
            delivery.ExpiresAt <= clock.GetUtcNow() ||
            delivery.ExpiresAt > clock.GetUtcNow() + ArtifactContentLimits.MaxDeliveryLifetime)
            return Result<EvidenceArtifactDownloadLink>.Failure(new RequestError(RequestErrorKind.Conflict,
                "Verified available content could not be issued for delivery.", isTransient: true));

        allowed = await access.RequireAsync(context, request.TenantId, request.ArtifactId,
            request.ProgramId, request.AdvisorHandoffId, request.SelectedSource, ct)
            .ConfigureAwait(false);
        if (!allowed.IsSuccess)
            return Result<EvidenceArtifactDownloadLink>.Failure(allowed.Error);
        var unchanged = await metadata.CheckAsync(source.Metadata, ct).ConfigureAwait(false);
        if (!unchanged.IsSuccess)
            return Result<EvidenceArtifactDownloadLink>.Failure(unchanged.Error);

        var result = new EvidenceArtifactDownloadLink(delivery.Location, delivery.ExpiresAt);
        return await executor.ExecuteAsync(new EvidenceArtifact(request.TenantId, request.ArtifactId), artifact =>
        {
            if (artifact.CommittedStreamPosition != source.Metadata.SourcePosition ||
                artifact.State != EvidenceArtifactStates.Available ||
                artifact.ContentSha256 != source.Metadata.ContentSha256 ||
                artifact.ContentLength != source.Metadata.ContentLength)
                return AggregateOutcome.Discard(Result<EvidenceArtifactDownloadLink>.Failure(
                    new RequestError(RequestErrorKind.Conflict,
                        "The evidence artifact changed before the download was recorded.", isTransient: true)));
            var failure = artifact.RecordDownload(artifact.Revision, context.RequestId, purpose, actor,
                clock.GetUtcNow(), source.Metadata.ContentSha256, source.Metadata.ContentLength);
            return CommandFailureRequestAdapter.ToOutcome(failure, result);
        }, context, ct).ConfigureAwait(false);
    }

    static bool PersonalHttpActor(System.Security.Claims.ClaimsPrincipal principal,
        RequestInvocation invocation, Uuid tenantId, out ActorReference actor)
    {
        actor = null!;
        if (invocation is not HttpInvocation || RequestActor.IsSystem(principal) ||
            !UserIdentityClaims.TryGetBdgrzSubject(principal, out var user))
            return false;
        actor = ActorReference.ForMember(RbacIds.Member(tenantId, user),
            UserIdentityClaims.BdgrzDisplay(principal, user));
        return true;
    }
}
