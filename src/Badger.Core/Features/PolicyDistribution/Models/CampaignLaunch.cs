using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.PolicyDistribution.Models;

/// <summary>
///     Launches a campaign as the root native operation of the campaign owner. The campaign id is the logical
///     operation identity: the material, the roster and the complete frozen audience are resolved only for a new
///     operation, so an exact retry replays the original registration even after the policy, the requirement or the
///     roster changed. The launch has no caller revision to compare.
/// </summary>
sealed class CampaignLaunch(NativeOperationExecutor operations, IImmutableContentStore content, TimeProvider clock, IAggregateReader? reader = null)
{
    public async ValueTask<Result<CampaignRegistration>> LaunchAsync<TRequest>(IRequestContext<TRequest> context,
        Uuid tenantId, Uuid programId, Uuid campaignId, string commandKind, TRequest request, DateOnly dueOn,
        string? instructions, Func<CancellationToken, ValueTask<Result<CampaignLaunchTerms>>> resolve,
        CancellationToken ct) where TRequest : IRequest<CampaignRegistration>
    {
        if (campaignId == Uuid.Empty)
            return Failure(RequestErrorKind.Validation, "A campaign launch requires a campaign id.");
        var actor = PolicyActor.From(context, tenantId);
        var now = clock.GetUtcNow();
        var stream = new PolicyDistributionCampaign(tenantId, campaignId).Stream;
        var provenance = PolicyCampaignContent.Provenance(campaignId, commandKind, stream, stream, actor.Reference,
            null, AuthoredIntentDigest.Compute(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);
        ImmutableContentRef? result = null;
        ImmutableContentRef? teams = null;
        ImmutableContentRef? entriesContent = null;
        CampaignLaunchTerms? terms = null;
        var launchedOn = DateOnly.FromDateTime(now.UtcDateTime);
        string? trimmed = null;
        var count = 0;
        string? wording = null;
        var outcome = await operations.ExecuteAsync(new NativeOperation<PolicyDistributionCampaign>(binding,
            () => new PolicyDistributionCampaign(tenantId, campaignId, campaignId), owner => owner.Acceptance,
            async (owner, token) =>
            {
                var prepared = owner.PrepareLaunch();
                if (!prepared.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
                var resolved = await resolve(token).ConfigureAwait(false);
                if (!resolved.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(resolved.Error!);
                terms = resolved.Value!;
                if (terms.Subject.Kind == "policy")
                    wording = reader is null ? PolicyDistributionCampaign.DefaultAcknowledgementText :
                        (await reader.HydrateAsync(new AcknowledgementWording(tenantId), token).ConfigureAwait(false)).Wording;
                if (CampaignRules.CheckLaunch(dueOn, launchedOn, instructions) is { } failure)
                    return Result<FirstResponseDescriptor>.Failure(failure.ToRequestError());
                trimmed = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim();
                var entries = CampaignRules.Entries(terms.Audience, dueOn);
                count = entries.Count;
                teams = await PolicyCampaignContent.WriteAsync(content, tenantId, PolicyCampaignContent.TeamsSchema,
                    terms.Teams, token).ConfigureAwait(false);
                entriesContent = await PolicyCampaignContent.WriteAsync(content, tenantId,
                    PolicyCampaignContent.EntriesSchema, entries, token).ConfigureAwait(false);
                var body = await PolicyCampaignContent.WriteAsync(content, tenantId,
                    PolicyCampaignContent.RegistrationSchema, new CampaignRegistration(campaignId, count, 1), token)
                    .ConfigureAwait(false);
                result = await PolicyCampaignContent.WriteResultAsync(content, tenantId,
                    PolicyCampaignContent.RegistrationSchema, body, token).ConfigureAwait(false);
                return Result<FirstResponseDescriptor>.Success(PolicyCampaignContent.OkResponse(
                    PolicyCampaignContent.RegistrationSchema, body));
            },
            (PolicyDistributionCampaign owner, ImmutableContentRef frozen) => owner.LaunchCampaign(provenance,
                programId, terms!.Subject, terms.AudienceKind, teams!, terms.RosterSnapshotId,
                terms.RosterContentSha256, launchedOn, dueOn, trimmed, count, actor.Reference, actor.MemberId, now,
                entriesContent!, frozen, result!, wording)), context, ct).ConfigureAwait(false);
        return await PolicyCampaignContent.ResponseAsync<CampaignRegistration>(content, tenantId, outcome, ct)
            .ConfigureAwait(false);
    }

    static Result<CampaignRegistration> Failure(RequestErrorKind kind, string message) =>
        Result<CampaignRegistration>.Failure(new RequestError(kind, message));
}

/// <summary>The exact material, audience rule and roster a new launch freezes.</summary>
sealed record CampaignLaunchTerms(CampaignSubject Subject, string AudienceKind, IReadOnlyList<string> Teams,
    Uuid RosterSnapshotId, string RosterContentSha256, RosterAudience Audience);
