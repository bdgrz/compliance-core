using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Content.Persistence;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Models;
namespace Badger.Features.Policies.Rules;

public static class PolicyContentStore
{
    public static async ValueTask<FrozenPolicyMutation> FreezeAsync(IImmutableContentStore content, PolicyRules after,
        PolicyMutationContent mutation, CancellationToken ct = default)
    {
        if (after.CurrentContent is not { } current || PolicyRules.ValidateContent(current) is not null)
            throw new ImmutableContentIntegrityException("The prepared Policy has no valid current content.");
        var realm = after.TenantId.ToString();
        var body = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(after.Id,
            PolicyFactContent.ContentSchema + ":" + AuthoredIntentDigest.Compute(current)),
            PolicyFactContent.ContentSchema, current, ct).ConfigureAwait(false);
        var header = after.Header(body);
        var state = after.Authority(header);
        var authority = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(after.Id,
            PolicyFactContent.AuthoritySchema + ":" + AuthoredIntentDigest.Compute(state)),
            PolicyFactContent.AuthoritySchema, state, ct).ConfigureAwait(false);
        var change = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), PolicyFactContent.ChangeSchema,
            mutation, ct).ConfigureAwait(false);
        return new FrozenPolicyMutation(header, change, authority);
    }
}
