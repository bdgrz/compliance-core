using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Commitments.Services;

public static class CommitmentContent
{
    public static async ValueTask<FrozenCommitmentMutation> FreezeAsync(IImmutableContentStore content, CommitmentRules after,
        CommitmentMutationContent mutation, CancellationToken ct = default)
    {
        if (after.CurrentContent is not { } current || CommitmentRules.Validate(after.Kind!, after.Identifier!, current.Statement,
            current.Context, current.SourceReference, after.ProviderId) is not null)
            throw new ImmutableContentIntegrityException("The prepared commitment has no valid current authored content.");
        var realm = after.TenantId.ToString();
        var body = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(after.Id,
            CommitmentFactContent.ContentSchema + ":" + AuthoredIntentDigest.Compute(current)),
            CommitmentFactContent.ContentSchema, current, ct).ConfigureAwait(false);
        var header = after.Header(body);
        var state = after.Authority(header);
        var authority = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(after.Id,
            CommitmentFactContent.AuthoritySchema + ":" + AuthoredIntentDigest.Compute(state)),
            CommitmentFactContent.AuthoritySchema, state, ct).ConfigureAwait(false);
        var change = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), CommitmentFactContent.ChangeSchema, mutation, ct).ConfigureAwait(false);
        return new FrozenCommitmentMutation(header, change, authority);
    }
}
