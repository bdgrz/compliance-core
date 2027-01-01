using System.Collections;
using System.Reflection;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Evidence.Tests;

public sealed class EvidenceRequestNativeHistoryTests
{
    [Fact]
    public async Task ShouldKeepOnlyLifecycleContentAndSelectedFenceGivenLongSettledUseHistory()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var source = new EvidenceRequest(tenant, program, id);
        var memberId = Uuid.CreateVersion4();
        var actor = ActorReference.ForMember(memberId, "Evidence owner");
        var opened = new EvidenceRequestOpened(tenant, program, id, "MFA policy", "Export the exact policy.",
            memberId, new DateOnly(2026, 10, 15), null, actor, NativeFacts.Now,
            NativeFacts.Root(source, id, nameof(OpenEvidenceRequest), null), NativeFacts.Ref(), NativeFacts.Ref());
        var fulfilled = new EvidenceRequestFulfilled(tenant, program, id, 2, Uuid.CreateVersion4(), actor,
            NativeFacts.Now.AddMinutes(1), NativeFacts.Root(source, Uuid.CreateVersion4(), nameof(FulfilEvidenceRequest), 1),
            NativeFacts.Ref(), NativeFacts.Ref());
        var facts = new List<DomainEvent> { opened, fulfilled };
        ReservationKey? selected = null;
        OperationProvenance? selectedOperation = null;
        ImmutableContentRef? selectedIntent = null;
        for (var index = 0; index < 128; index++)
        {
            var root = Uuid.CreateVersion4();
            var intent = NativeFacts.Ref(SourceUseAuthorizationIntent.Schema);
            var operation = new OperationProvenance(Uuid.CreateVersion4(), root, null, "Evidence use", actor,
                source.Stream, "initial", 2, new string('a', 64), NativeFacts.Now, source.Stream, source.Stream,
                source.Stream);
            facts.Add(new EvidenceRequestActionCompletionUseAuthorized(source.Stream, 2, 1, intent, null,
                operation, null, null));
            facts.Add(new EvidenceRequestActionCompletionUseSettled(source.Stream, 2, 1, intent, null,
                operation with { LogicalId = Uuid.CreateVersion4() }, null, null));
            if (selected is null)
            {
                selected = new ReservationKey(root, source.Stream, 1, source.Stream,
                    SourceUseReservations.PurposeName(SourceUsePurpose.ActionCompletionReview));
                selectedOperation = operation;
                selectedIntent = intent;
            }
        }
        var attached = facts.Select((fact, index) => DomainEventSeed.Attach(fact, source.Id, (ulong)index + 1)).ToArray();
        var store = new InMemoryEventStore();
        await store.AppendAsync(source.Stream, 0, attached, CancellationToken.None);
        var reader = new SourceUseAggregateReader(new ReplayReader(attached), store);

        // Act
        var owner = await reader.HydrateAsync(new EvidenceRequest(tenant, program, id).ForSourceUses(selected!), TestContext.Current.CancellationToken);
        var retained = typeof(EvidenceRequest).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(owner) is ICollection { Count: > 2 }).ToArray();
        var refusal = Assert.Throws<InvalidOperationException>(() => owner.AuthorizeActionCompletionUse(
            selectedOperation! with { LogicalId = Uuid.CreateVersion4() }, selectedIntent!, 1));

        // Assert
        Assert.Empty(retained);
        Assert.Equal(2, owner.Revision);
        Assert.Equal((ulong)attached.Length, owner.Version);
        Assert.Equal(128UL, owner.Uses.Generation);
        Assert.False(owner.Uses.HasActiveUse);
        Assert.True(owner.Uses.Find(selected!)!.IsSettled);
        Assert.Equal(NativeFactReference.Of(source.Stream, attached[2]), owner.Uses.GrantOf(selected!)!.GrantEvent);
        Assert.Equal(opened.Metadata, owner.Opened!.Metadata);
        Assert.Equal(fulfilled.Metadata, owner.FulfilledFact!.Metadata);
        Assert.Equal(fulfilled.Metadata.EventId, owner.Latest!.Metadata.EventId);
        Assert.Equal(fulfilled.ArtifactId, owner.View()!.ArtifactId);
        Assert.Contains("never after its fence", refusal.Message, StringComparison.Ordinal);
        Assert.Empty(new AggregateScenario<EvidenceRequest>(owner).PendingEvents);
    }

    sealed class ReplayReader(DomainEvent[] facts) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct = default)
            where TAggregate : Aggregate
        {
            ct.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new AggregateScenario<TAggregate>(aggregate)
                .Given(facts[(int)aggregate.Version..]).Aggregate);
        }
    }
}
