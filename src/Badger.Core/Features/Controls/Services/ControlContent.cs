using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Content.Persistence;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Controls.Services;

/// <summary>Publishes complete current authority and operation changes without putting read-history snapshots in the owner.</summary>
public static class ControlContent
{
    public static async ValueTask<FrozenControlMutation> FreezeAsync(IImmutableContentStore content,
        ControlRules after, ControlMutationContent mutation, CancellationToken ct = default)
    {
        if (after.CurrentContent is not { } current || ControlRules.ValidateContent(current) is not null)
            throw new ImmutableContentIntegrityException("The prepared Control has no valid authored current content.");
        var realm = after.TenantId.ToString();
        var draft = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(after.Id,
            ControlFactContent.DraftSchema + ":" + AuthoredIntentDigest.Compute(current)),
            ControlFactContent.DraftSchema, current, ct).ConfigureAwait(false);
        var header = after.Header(draft);
        var state = after.Authority(header);
        var authority = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(after.Id,
            ControlFactContent.AuthoritySchema + ":" + AuthoredIntentDigest.Compute(state)),
            ControlFactContent.AuthoritySchema, state, ct).ConfigureAwait(false);
        var change = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(),
            ControlFactContent.ChangeSchema, mutation, ct).ConfigureAwait(false);
        return new FrozenControlMutation(header, change, authority);
    }
}
