using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.History;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Projections;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.PolicyDistribution.Rules;

/// <summary>
///     Verifies a receiver's proven source: the frozen closure intent and its complete participant requirements are read
///     from verified immutable content, and the accepted closure fact (or its terminal fact) is found on the
///     authoritative campaign owner. The source reference only names the fact; nothing the caller states is trusted
///     until the owner confirms it.
/// </summary>
sealed class PolicyCampaignClosureVerifier(IAggregateReader reader, IImmutableContentStore content,
    IDomainEventReader events)
{
    /// <summary>Verifies the accepted closure fact named by <paramref name="source" />.</summary>
    public async ValueTask<PolicyCampaignClosure> VerifyAcceptedAsync(NativeFactReference source,
        ImmutableContentRef intentReference, Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        var loaded = await ReadAcceptedAsync(source, intentReference, operationId, commandId, ct).ConfigureAwait(false);
        return loaded.Error is not null ? loaded : await PrepareAsync(loaded, ct).ConfigureAwait(false);
    }

    /// <summary>Resolves only the exact native acceptance, before any immutable preparation or receiver replay.</summary>
    public async ValueTask<PolicyCampaignClosure> ReadAcceptedAsync(NativeFactReference source,
        ImmutableContentRef intentReference, Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        var loaded = await LoadNativeAsync(source, intentReference, operationId, commandId, ct).ConfigureAwait(false);
        if (loaded.Error is not null)
            return loaded;
        var accepted = loaded.Accepted!;
        return accepted.Metadata.EventId != source.EventId || accepted.Metadata.AggregateVersion != source.AggregateVersion
            ? PolicyCampaignClosure.Failed(Permanent("The source is not the accepted closure of this campaign."))
            : loaded;
    }

    /// <summary>Verifies the terminal closed or canceled fact named by <paramref name="source" />.</summary>
    public async ValueTask<PolicyCampaignClosure> VerifyTerminalAsync(NativeFactReference source,
        ImmutableContentRef intentReference, Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        var loaded = await LoadNativeAsync(source, intentReference, operationId, commandId, ct).ConfigureAwait(false);
        if (loaded.Error is not null)
            return loaded;
        var campaign = loaded.Campaign!;
        var accepted = campaign.ClosureFor(operationId);
        if (accepted is null)
            return PolicyCampaignClosure.Failed(Transient("The accepted closure is not visible yet."));
        DomainEvent? terminal = campaign.Closing is { } closed && closed.Operation.RootOperationId == operationId
            ? closed
            : campaign.CanceledFor(operationId);
        if (terminal is null)
            return PolicyCampaignClosure.Failed(Transient("Neither the closed campaign nor the cancellation is visible yet."));
        return source.Stream != campaign.Stream || terminal.Metadata.EventId != source.EventId ||
               terminal.Metadata.AggregateVersion != source.AggregateVersion
            ? PolicyCampaignClosure.Failed(Permanent("The source is not the terminal fact of this closure."))
            : await PrepareAsync(loaded with { Accepted = accepted }, ct).ConfigureAwait(false);
    }

    async ValueTask<PolicyCampaignClosure> LoadNativeAsync(NativeFactReference source, ImmutableContentRef intentReference,
        Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(intentReference);
        if (!Uuid.TryParse(source.Stream.Realm, System.Globalization.CultureInfo.InvariantCulture, out var tenantId) ||
            !Uuid.TryParse(source.Stream.Resource, System.Globalization.CultureInfo.InvariantCulture, out var campaignId) ||
            source.Stream.Area != PolicyDistributionCampaign.Area)
            return PolicyCampaignClosure.Failed(Permanent("The closure names another campaign stream."));
        var campaign = await new PolicyCampaignReader(reader, events).ReadAsync(tenantId, campaignId,
            commandId, selectedClosureRootId: operationId, ct: ct).ConfigureAwait(false);
        if (campaign.Stream != source.Stream)
            return PolicyCampaignClosure.Failed(Permanent("The closure names another campaign stream."));
        if (campaign.ClosureFor(operationId) is not { } accepted)
            return PolicyCampaignClosure.Failed(Transient("The accepted closure is not visible yet."));
        return accepted.Intent != intentReference
            ? PolicyCampaignClosure.Failed(Permanent("The command differs from the frozen closure intent."))
            : new PolicyCampaignClosure(campaign, accepted, null, null, null);
    }

    /// <summary>Binds the extra immutable source terms before deciding a receiver whose command contains them.</summary>
    public async ValueTask<PolicyCampaignClosure> BindAsync(PolicyCampaignClosure closure, CancellationToken ct)
    {
        var campaign = closure.Campaign!;
        var accepted = closure.Accepted!;
        ClosureIntent intent;
        try
        {
            intent = await PolicyCampaignContent.ReadAsync<ClosureIntent>(content, campaign.TenantId, accepted.Intent, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            ct.ThrowIfCancellationRequested();
            return PolicyCampaignClosure.Failed(new RequestError(RequestErrorKind.Conflict,
                $"The frozen closure cannot be verified: {exception.Message}",
                isTransient: exception is ImmutableContentUnavailableException));
        }
        var expected = PolicyCampaignContent.HeaderOf(accepted.Operation, campaign.Stream, campaign.Stream,
            accepted.Operation.AcceptedAt);
        return intent.Header != expected || intent.ParentKind != ClosureParentKind.PolicyCampaign ||
            intent.SourceUses is null || !PolicyCampaignHistory.Reference(intent.SourceUses.Content, SourceUseRequirement.Schema) ||
            intent.ParentId != campaign.Id || intent.ParentGeneration != (ulong)accepted.Generation
            ? PolicyCampaignClosure.Failed(Permanent("The command differs from the frozen closure intent."))
            : closure with { Intent = intent };
    }

    /// <summary>Verifies complete immutable feasibility after the required source terms and native receipt decision.</summary>
    public async ValueTask<PolicyCampaignClosure> PrepareAsync(PolicyCampaignClosure closure, CancellationToken ct)
    {
        var bound = closure.Intent is null ? await BindAsync(closure, ct).ConfigureAwait(false) : closure;
        if (bound.Error is not null)
            return bound;
        try
        {
            return bound with
            {
                Participants = await ReadParticipantsAsync(bound.Campaign!, bound.Accepted!, bound.Intent!, ct)
                .ConfigureAwait(false)
            };
        }
        catch (ImmutableContentIntegrityException exception)
        {
            ct.ThrowIfCancellationRequested();
            return PolicyCampaignClosure.Failed(new RequestError(RequestErrorKind.Conflict,
                $"The frozen closure cannot be verified: {exception.Message}",
                isTransient: exception is ImmutableContentUnavailableException));
        }
    }

    async Task<IReadOnlyList<ClosureParticipant>> ReadParticipantsAsync(PolicyCampaignSnapshot campaign,
        PolicyCampaignClosureAccepted accepted, ClosureIntent intent, CancellationToken ct)
    {
        if (!PolicyCampaignHistory.Reference(intent.AuthoredDecision, PolicyCampaignContent.CloseCommandSchema) ||
            intent.AdmittedChildren is null || intent.SourceUses is null || intent.AdmittedChildren.ItemSchema != PolicyCampaignContent.AdmittedResultSchema ||
            intent.AdmittedChildren.Order != SelectionOrder.Authored ||
            !PolicyCampaignHistory.Reference(intent.AdmittedChildren.Content, PolicyCampaignContent.AdmittedResultSchema) ||
            intent.SourceUses.ItemSchema != SourceUseRequirement.Schema || intent.SourceUses.Order != SelectionOrder.CanonicalKey ||
            !PolicyCampaignHistory.Reference(intent.SourceUses.Content, SourceUseRequirement.Schema))
            throw new ImmutableContentIntegrityException("The closure manifests name another typed complete selection.");
        var admitted = await PolicyCampaignContent.ReadManifestAsync<CampaignAdmittedResult>(content, campaign.TenantId,
            intent.AdmittedChildren, ct).ConfigureAwait(false);
        var expected = campaign.Admitted.Where(value => value.Metadata.AggregateVersion < accepted.Metadata.AggregateVersion).ToArray();
        if (admitted.Count != expected.Length)
            throw new ImmutableContentIntegrityException("The closure does not cover every result admitted before its exact acceptance.");
        for (var index = 0; index < expected.Length; index++)
        {
            var value = admitted[index];
            var fact = expected[index];
            if (value is null || value.PersonId == Uuid.Empty || value.OperationId != fact.Operation.RootOperationId ||
                value.Admission != NativeFactReference.Of(campaign.Stream, fact) ||
                value.Kind != PolicyDistributionCampaign.KindOf(fact) ||
                PolicyCampaignParticipant.StreamOf(campaign.TenantId, campaign.Id, value.PersonId) != fact.Operation.AffectedOwner)
                throw new ImmutableContentIntegrityException("The closure admitted-result selection differs from its exact native acceptance prefix.");
        }
        var groups = admitted.GroupBy(value => PolicyCampaignParticipant.StreamOf(campaign.TenantId, campaign.Id, value.PersonId))
            .ToDictionary(static group => group.Key, static group => group.ToArray());
        var requirements = await PolicyCampaignContent.ReadManifestAsync<SourceUseRequirement>(content, campaign.TenantId,
            intent.SourceUses, ct).ConfigureAwait(false);
        var selected = new HashSet<EventStreamAddress>();
        var participants = new List<ClosureParticipant>();
        if (requirements.Count != groups.Count)
            throw new ImmutableContentIntegrityException("The closure does not hold every participant with an admitted result.");
        foreach (var requirement in requirements)
        {
            if (requirement is null || requirement.SourceOwner is null || !selected.Add(requirement.SourceOwner) ||
                !groups.TryGetValue(requirement.SourceOwner, out var results) ||
                requirement.ResourceRevision != (ulong)results.Length || requirement.ContentEvent != results[^1].Admission ||
                requirement.Purpose != SourceUsePurpose.CampaignClosure ||
                !PolicyCampaignHistory.Reference(requirement.RequiredFacts, PolicyCampaignContent.AdmittedResultsSchema))
                throw new ImmutableContentIntegrityException("The participant use differs from the complete exact admitted-result prefix.");
            var pinned = await PolicyCampaignContent.ReadAsync<IReadOnlyList<CampaignAdmittedResult>>(content,
                campaign.TenantId, requirement.RequiredFacts, ct).ConfigureAwait(false);
            if (!pinned.SequenceEqual(results))
                throw new ImmutableContentIntegrityException("The participant use omits or changes an exact admitted-result proof.");
            participants.Add(new ClosureParticipant(requirement, results[0].PersonId));
        }
        return participants;
    }

    static RequestError Permanent(string message) => new(RequestErrorKind.Conflict, message, false);

    static RequestError Transient(string message) => new(RequestErrorKind.Conflict, message, true);
}
