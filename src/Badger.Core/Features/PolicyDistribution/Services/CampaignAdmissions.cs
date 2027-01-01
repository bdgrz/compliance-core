using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Events;
namespace Badger.Features.PolicyDistribution.Services;

/// <summary>Reads what an admitted participant result froze, from the verified intent and authored content.</summary>
static class CampaignAdmissions
{
    public static Task<ChildAdmissionIntent> ReadIntentAsync(IImmutableContentStore content, Uuid tenantId,
        PolicyParticipantResultAdmitted admitted, CancellationToken ct) =>
        PolicyCampaignContent.ReadAsync<ChildAdmissionIntent>(content, tenantId, admitted.Intent, ct);

    /// <summary>The complete normalized request the admission froze as the child's authored content.</summary>
    public static async Task<T> ReadAuthoredAsync<T>(IImmutableContentStore content, Uuid tenantId,
        PolicyParticipantResultAdmitted admitted, CancellationToken ct) where T : notnull
    {
        var intent = await ReadIntentAsync(content, tenantId, admitted, ct).ConfigureAwait(false);
        return await PolicyCampaignContent.ReadAsync<T>(content, tenantId, intent.CanonicalAuthoredContent, ct)
            .ConfigureAwait(false);
    }
}
