using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Boundaries.Services;

public static class BoundaryContentFreezer
{
    public static async ValueTask<FrozenBoundaryMutation> FreezeAsync(IImmutableContentStore content, BoundaryRules after,
        BoundaryMutationContent mutation, CancellationToken ct = default)
    {
        if (after.CurrentContent is not { } current)
            throw new ImmutableContentIntegrityException("The prepared boundary has no authored content.");
        var realm = after.TenantId.ToString();
        var body = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(after.Id,
            BoundaryFactContent.ContentSchema + ":" + AuthoredIntentDigest.Compute(current)),
            BoundaryFactContent.ContentSchema, current, ct).ConfigureAwait(false);
        var header = after.Header(body);
        var state = after.Authority(header);
        var authority = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(after.Id,
            BoundaryFactContent.AuthoritySchema + ":" + AuthoredIntentDigest.Compute(state)),
            BoundaryFactContent.AuthoritySchema, state, ct).ConfigureAwait(false);
        var change = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), BoundaryFactContent.ChangeSchema, mutation, ct).ConfigureAwait(false);
        return new FrozenBoundaryMutation(header, change, authority);
    }
}
