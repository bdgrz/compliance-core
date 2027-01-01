using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.History;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Projections;
using Badger.Features.Workforce.Rules;
using Badger.Features.Workforce.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Content.Persistence;
using Badger.Features.Workforce.Events;
namespace Badger.Features.Workforce.Readers;

/// <summary>Verified current or exact historical producing values; never a projection or live replacement for a source version.</summary>
public sealed class PersonReader(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content)
{
    public async Task<PersonReadSnapshot> ReadAsync(Uuid tenant, Uuid id, CancellationToken ct = default) =>
        await ReadAsync(await reader.HydrateAsync(new Person(tenant, id), ct).ConfigureAwait(false), ct).ConfigureAwait(false);
    public async Task<PersonReadSnapshot> ReadAsync(Person owner, CancellationToken ct = default)
    {
        var facts = await PersonHistory.ReadAsync(owner, events, ct).ConfigureAwait(false);
        if (!owner.IsCreated)
            return new(owner, null);
        var view = facts[^1] is IPersonNativeFact ? await ReadNativeAsync(facts, facts[^1], ct).ConfigureAwait(false) : Legacy(owner, facts);
        if (view is null || PersonContent.Header(view) != owner.Header)
            throw new ImmutableContentIntegrityException("The current person values differ from their exact native header.");
        return new(owner, view);
    }
    public async Task<PersonView> ReadFactAsync(DomainEvent fact, CancellationToken ct = default)
    {
        if (fact is not IPersonNativeFact native)
            throw new ImmutableContentIntegrityException("The source is not a native person fact.");
        var owner = await reader.HydrateAsync(new Person(native.Header.TenantId, native.Header.PersonId, native.Operation.LogicalId), ct).ConfigureAwait(false);
        var facts = await PersonHistory.ReadAsync(owner, events, ct).ConfigureAwait(false);
        var actual = facts.FirstOrDefault(value => value.Metadata.EventId == fact.Metadata.EventId);
        if (actual is null)
            throw new ImmutableContentUnavailableException("The exact producing person fact is not visible.");
        if (!actual.Equals(fact) || actual.Metadata != fact.Metadata)
            throw new ImmutableContentIntegrityException("The person producing source differs from actual payload/full metadata.");
        return await ReadNativeAsync(facts, actual, ct).ConfigureAwait(false);
    }
    async Task<PersonView> ReadNativeAsync(IReadOnlyList<DomainEvent> facts, DomainEvent fact, CancellationToken ct)
    {
        var native = (IPersonNativeFact)fact;
        var realm = native.Header.TenantId.ToString();
        var view = await content.ReadJsonAsync<PersonView>(realm, native.Content, ct).ConfigureAwait(false);
        var mutation = await content.ReadJsonAsync<PersonChangeContent>(realm, native.Change, ct).ConfigureAwait(false);
        var index = facts.ToList().IndexOf(fact);
        PersonHeader? before = null;
        Badger.Features.Proofs.Models.ImmutableContentRef? prior = null;
        foreach (var value in facts.Take(index))
        {
            if (value is IPersonNativeFact previous)
            { before = previous.Header; prior = previous.Content; }
            else
                before = PersonHistory.NextLegacy(native.Header.TenantId, native.Header.PersonId, before, value);
        }
        if (mutation.Before != before || mutation.BeforeContent != prior || mutation.After != native.Header || mutation.Content != native.Content ||
            mutation.CommandKind != native.Operation.CommandKind || mutation.Changed != native.Changed || PersonContent.Header(view) != native.Header ||
            view.SourceKind != "manual" || view.RestrictedFieldsRedacted)
            throw new ImmutableContentIntegrityException("The immutable person body/mutation differs from its exact producing transition.");
        if (fact is PersonDetailsChanged changed)
        {
            var beforeView = prior is not null
                ? await content.ReadJsonAsync<PersonView>(realm, prior, ct).ConfigureAwait(false)
                : Legacy(new Person(native.Header.TenantId, native.Header.PersonId), facts.Take(index).ToArray());
            if (beforeView is null || PersonContent.Header(beforeView) != before ||
                PersonContent.DetailChanges(beforeView, view) != changed.ChangedFields)
                throw new ImmutableContentIntegrityException("The named person changed fields differ from their exact historical values.");
        }
        if (fact is PersonLinkedToMember or PersonUnlinkedFromMember)
        {
            var beforeView = prior is not null
                ? await content.ReadJsonAsync<PersonView>(realm, prior, ct).ConfigureAwait(false)
                : Legacy(new Person(native.Header.TenantId, native.Header.PersonId), facts.Take(index).ToArray());
            var link = fact is PersonLinkedToMember added ? added.Link : ((PersonUnlinkedFromMember)fact).Link;
            if (beforeView is null || PersonContent.Header(beforeView) != before || mutation.MemberLink != link)
                throw new ImmutableContentIntegrityException("The person member fact differs from its exact prior content or admitted link.");
            var rules = new PersonRules(native.Header.TenantId, native.Header.PersonId, beforeView);
            var failure = fact is PersonLinkedToMember
                ? rules.LinkMember(link, native.Operation.Actor, native.Operation.AcceptedAt)
                : rules.UnlinkMember(link, native.Operation.Actor, native.Operation.AcceptedAt);
            if (failure is not null || !rules.HasChanges || ContentDigest.OfJson(rules.Current!) != ContentDigest.OfJson(view))
                throw new ImmutableContentIntegrityException("The person member fact has another exact many-member transition.");
        }
        return view;
    }
    static PersonView? Legacy(Person owner, IReadOnlyList<DomainEvent> facts)
    {
        var rules = new PersonRules(owner.TenantId, owner.Id);
        foreach (var fact in facts)
            rules.Observe(fact);
        return rules.Current;
    }
}
