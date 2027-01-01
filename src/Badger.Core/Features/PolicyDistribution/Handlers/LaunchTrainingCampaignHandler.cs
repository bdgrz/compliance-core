using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.PolicyDistribution.Projections;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Rules;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
namespace Badger.Features.PolicyDistribution.Handlers;

/// <summary>Launches completion tracking for the exact latest training requirement version.</summary>
sealed class LaunchTrainingCampaignHandler(CampaignLaunch launch, IAggregateReader reader, IDomainEventReader events,
    IImmutableContentStore content) : IRequestHandler<LaunchTrainingCampaign, CampaignRegistration>
{
    public ValueTask<Result<CampaignRegistration>> HandleAsync(IRequestContext<LaunchTrainingCampaign> context,
        CancellationToken ct) =>
        PolicyCampaignFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    ValueTask<Result<CampaignRegistration>> HandleCoreAsync(IRequestContext<LaunchTrainingCampaign> context,
        CancellationToken ct)
    {
        var request = context.Request;
        return launch.LaunchAsync(context, request.TenantId, request.ProgramId, request.CampaignId,
            nameof(LaunchTrainingCampaign), request, request.DueOn, request.Instructions, ResolveAsync, ct);

        async ValueTask<Result<CampaignLaunchTerms>> ResolveAsync(CancellationToken token)
        {
            var requirement = await reader.HydrateAsync(new TrainingRequirement(request.TenantId,
                request.RequirementId), token).ConfigureAwait(false);
            if (!requirement.IsDefined || requirement.ProgramId != request.ProgramId ||
                request.RequirementVersion < 1 || request.RequirementVersion > requirement.CurrentVersion)
                return Result<CampaignLaunchTerms>.Failure(new RequestError(
                    RequestErrorKind.NotFound, "The training requirement version was not found."));
            if (request.RequirementVersion != requirement.CurrentVersion)
                return Result<CampaignLaunchTerms>.Failure(new RequestError(
                    RequestErrorKind.Conflict, "Only the latest training requirement version can be launched."));
            var roster = await RosterSnapshotSource.ReadAsync(reader, request.TenantId,
                request.RosterSnapshotId, token).ConfigureAwait(false);
            if (!roster.IsSuccess)
                return Result<CampaignLaunchTerms>.Failure(roster.Error);
            TrainingRequirementView view;
            try
            {
                view = (await TrainingRequirementRules.ViewAsync(content, events, requirement, request.RequirementVersion,
                    token).ConfigureAwait(false))!;
            }
            catch (ImmutableContentIntegrityException exception)
            {
                return Result<CampaignLaunchTerms>.Failure(new RequestError(RequestErrorKind.Conflict,
                    $"The training requirement content cannot be verified: {exception.Message}",
                    exception is ImmutableContentUnavailableException));
            }

            var teams = view.Content.AudienceTeams ?? [];
            var audience = RosterAudience.Evaluate(roster.Value.Roster, view.Content.AudienceKind, teams);
            var subject = new CampaignSubject("training", view.RequirementId, view.Identifier,
                view.Content.CourseName, view.Version, view.ContentSha256);
            return Result<CampaignLaunchTerms>.Success(new CampaignLaunchTerms(subject, view.Content.AudienceKind,
                teams, request.RosterSnapshotId, roster.Value.Roster.ContentSha256, audience));
        }
    }
}
