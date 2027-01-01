using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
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
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Policies.Contracts;
using Badger.Features.Policies.Projections;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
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
using Badger.Features.Work.Models;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Policies.Readers;

/// <summary>Verified full read composition over native source facts and their immutable bodies, outside command state.</summary>
public sealed class PolicyReader(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content)
{
    public async ValueTask<PolicyReadSnapshot> ReadAsync(Uuid tenant, Uuid policy, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new Policy(tenant, policy), ct).ConfigureAwait(false);
        return await ReadAsync(owner, owner.ProgramId, ct).ConfigureAwait(false);
    }
    public async ValueTask<PolicyReadSnapshot> ReadAsync(Uuid tenant, Uuid program, Uuid policy, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new Policy(tenant, policy), ct).ConfigureAwait(false);
        return await ReadAsync(owner, program, ct).ConfigureAwait(false);
    }
    public async ValueTask<PolicyRules> RulesAsync(Uuid tenant, Uuid policy, CancellationToken ct = default) =>
        (await ReadAsync(tenant, policy, ct).ConfigureAwait(false)).Rules;
    public async ValueTask<PolicyRules> RulesAsync(Uuid tenant, Uuid program, Uuid policy, CancellationToken ct = default) =>
        (await ReadAsync(tenant, program, policy, ct).ConfigureAwait(false)).Rules;

    internal async ValueTask<PolicyReadSnapshot> ReadAsync(Policy owner, Uuid program, CancellationToken ct)
    {
        var rules = new PolicyRules(owner.TenantId, owner.Id);
        if (!owner.IsCreated || owner.ProgramId != program)
            return new PolicyReadSnapshot(owner, rules, false);
        var sequence = 0L;
        IPolicyFact? last = null;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(owner.TenantId.ToString(), Policy.Area,
            owner.Id.ToString()), EventCursor.Start, ct).ConfigureAwait(false))
        {
            if (record.Event.Metadata.IsAudit)
                continue;
            if (record.Event is not IPolicyFact fact || fact.NativeSequence != sequence + 1 || fact.NativeSequence > owner.NativeSequence)
                throw new ImmutableContentIntegrityException("The Policy source has another exact native acceptance sequence.");
            var mutation = await PolicyFactContent.ReadChangeAsync(content, fact, ct).ConfigureAwait(false);
            rules.Apply(mutation.Change);
            var current = await PolicyFactContent.ReadContentAsync(content, fact, ct).ConfigureAwait(false);
            if (rules.CurrentContent is null || PolicyRules.Hash(current) != PolicyRules.Hash(rules.CurrentContent) ||
                rules.Header(fact.Header.Content) != fact.Header || fact.Authority.Schema != PolicyFactContent.AuthoritySchema)
                throw new ImmutableContentIntegrityException("The Policy body and compact source authority differ.");
            var authority = await content.ReadJsonAsync<PolicyAuthorityContent>(owner.TenantId.ToString(), fact.Authority, ct).ConfigureAwait(false);
            if (ContentDigest.OfJson(authority) != ContentDigest.OfJson(rules.Authority(fact.Header)))
                throw new ImmutableContentIntegrityException("The Policy current author and content authority differs from its source.");
            last = fact;
            sequence = fact.NativeSequence;
            if (sequence == owner.NativeSequence)
                break;
        }
        if (sequence != owner.NativeSequence || last is null)
            throw new ImmutableContentUnavailableException("The exact Policy native source cut is not visible yet.");
        if (last.Header != owner.Header || last.Authority != owner.CurrentAuthority)
            throw new ImmutableContentIntegrityException("The reconstructed Policy differs from its hydrated native owner cut.");
        rules.ClearPendingChanges();
        rules.SourcePhysicalPosition = owner.CommittedStreamPosition;
        return new PolicyReadSnapshot(owner, rules);
    }
}
