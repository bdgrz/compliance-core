using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SourceUse.Models;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The draft rule catalog pair of the generic acquire receiver: it holds the exact draft rule version a partner evaluation pinned at admission. A stale
///     or ineligible source rejects the personal decision and fences the key through the abort path.
/// </summary>
sealed class AuthorizeIndependenceRuleCatalogEngagementUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, EngagementUseVerifier verifier, IndependenceRuleCatalogReader catalogs)
    : EngagementUseAuthorizeHandler<IndependenceRuleCatalog, AuthorizeIndependenceRuleCatalogEngagementUse>(reader, executor, content, clock, verifier)
{
    protected override string CommandKind => nameof(AuthorizeIndependenceRuleCatalogEngagementUse);

    protected override IndependenceRuleCatalog Open(AuthorizeIndependenceRuleCatalogEngagementUse request, Uuid selectedCommandId) =>
        new(selectedCommandId);

    protected override async ValueTask<Result> VerifyPinnedAsync(IndependenceRuleCatalog owner,
        SourceUseRequirement requirement, CancellationToken ct)
    {
        if (!IsPinned(owner, requirement))
            return Stale("The rule catalog changed after the decision was admitted.");
        IndependenceRuleVersionView rules;
        try
        {
            rules = await Content.ReadJsonAsync<IndependenceRuleVersionView>(EngagementPersonalDecisionEffects.PlatformRealm,
                requirement.RequiredFacts, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Stale($"The pinned rule content cannot be verified: {exception.Message}");
        }

        try
        {
            var draft = await catalogs.FindVersionAsync(rules.Version, ct).ConfigureAwait(false);
            return draft is not null && IndependenceSourceDigest.RuleContent(draft.Content) ==
                IndependenceSourceDigest.RuleContent(rules.Content)
                ? Result.Success
                : Stale("The pinned rule version is not the retained draft.");
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result.Failure(IndependenceCatalogContent.Failure(error));
        }
    }

    protected override bool IsPinned(IndependenceRuleCatalog owner, SourceUseRequirement requirement) =>
        owner.LatestRevision is { } latest && requirement.ContentEvent.Stream == owner.Stream &&
        latest.Metadata.EventId == requirement.ContentEvent.EventId && latest.Metadata.AggregateVersion == requirement.ContentEvent.AggregateVersion &&
        (ulong)owner.Sequence == requirement.ResourceRevision;

    protected override Func<IndependenceRuleCatalog, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (IndependenceRuleCatalog owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.AuthorizeEngagementUse(provenance, intent, generation);
}
