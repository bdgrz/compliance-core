using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.Rules;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.PolicyDistribution.Handlers;

sealed class ListCampaignParticipantsHandler(CampaignSource campaigns, TimeProvider clock)
    : IRequestHandler<ListCampaignParticipants, Page<CampaignParticipantView>>
{
    static readonly string[] States =
        ["pending", "overdue", "acknowledged", "completed", "excepted", "removed"];

    public ValueTask<Result<Page<CampaignParticipantView>>> HandleAsync(
        IRequestContext<ListCampaignParticipants> context, CancellationToken ct) =>
        PolicyCampaignFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<Page<CampaignParticipantView>>> HandleCoreAsync(
        IRequestContext<ListCampaignParticipants> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.State is { } state && !States.Contains(state))
            return Result<Page<CampaignParticipantView>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "The state must be pending, overdue, acknowledged, completed, excepted, or removed."));
        var campaign = await campaigns.ReadAsync(request.TenantId, request.ProgramId, request.CampaignId, ct)
            .ConfigureAwait(false);
        return campaign.IsSuccess
            ? ControlActivationSource.Paginate(campaign.Value.ParticipantViews(request.AsOf ??
                PolicySource.Today(clock), request.State), request.Limit, request.Cursor, "campaign participants")
            : Result<Page<CampaignParticipantView>>.Failure(campaign.Error);
    }
}
