using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.PolicyDistribution.Handlers;

/// <summary>
///     The Compliance Lead's exception approval. Until a dedicated role exists, the Compliance
///     Lead is an organization-wide program manager (as for M0-D05 scope approval). HTTP-only. The campaign admits the
///     complete exception at the expected campaign revision; the participant applies it afterwards.
/// </summary>
sealed class ApproveCampaignWaiverHandler(CampaignSource campaigns, IAggregateReader reader,
    IAccessGrantPermissionAuthorizer permissions, IImmutableContentStore content, TimeProvider clock,
    PolicyParticipantAdmission admission)
    : IRequestHandler<ApproveCampaignWaiver, OperationAcceptedResponse>
{
    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<ApproveCampaignWaiver> context, CancellationToken ct) =>
        PolicyCampaignFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<OperationAcceptedResponse>> HandleCoreAsync(
        IRequestContext<ApproveCampaignWaiver> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Campaign exception approval requires personal HTTP submission."));
        var request = context.Request;
        var actor = PolicyActor.From(context, request.TenantId);
        var visibility = await permissions.GetProgramVisibilityAsync(request.TenantId,
            actor.UserId, actor.MemberId, IProgramScopedRequest.ManagementPermission, ct)
            .ConfigureAwait(false);
        if (!visibility.OrganizationWide)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(
                RequestErrorKind.Forbidden,
                "Campaign exceptions require organization-wide program management."));
        var person = await reader.HydrateAsync(new Person(request.TenantId, request.PersonId), ct)
            .ConfigureAwait(false);
        if (person.CorrelatedUserId == actor.UserId)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(
                RequestErrorKind.Forbidden, "A member cannot approve their own exception."));
        var source = await campaigns.ReadOwnerAsync(request.TenantId, request.ProgramId, request.CampaignId,
            request.CommandId, ct).ConfigureAwait(false);
        if (!source.IsSuccess)
            return Result<OperationAcceptedResponse>.Failure(source.Error);
        var now = clock.GetUtcNow();
        var plan = new ParticipantAdmissionPlan(request.CommandId, request.PersonId, request.ExpectedCampaignRevision,
            nameof(ApproveCampaignWaiver), AdmittedChildKind.CampaignWaiver,
            PolicyCampaignContent.WaiverCommandSchema, actor.Reference, null, false, now);
        return await admission.AdmitAsync(context, request.TenantId, request.ProgramId, request.CampaignId, plan, request,
            current => CampaignRules.CheckWaiverAsync(content, current, request, now, ct), ct).ConfigureAwait(false);
    }
}
