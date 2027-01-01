using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Programs.Tests;

public sealed class ProductClientServiceMetadataCommitmentTests
{
    [Theory]
    [InlineData("correlation", false)]
    [InlineData("causation", false)]
    [InlineData("execution", false)]
    [InlineData("actor", false)]
    [InlineData("correlation", true)]
    [InlineData("causation", true)]
    [InlineData("execution", true)]
    [InlineData("actor", true)]
    public async Task ShouldRejectDifferentUnselectedSavedMetadataGivenCapturedServicePrefix(string field, bool execute)
    {
        // Arrange
        await using var original = new ProductClientServiceFixture();
        var tenant = Uuid.CreateVersion4();
        var service = Uuid.CreateVersion4();
        var rules = new ProductClientServiceRules(tenant, service);
        var member = Uuid.CreateVersion4();
        var at = new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);
        Assert.True(rules.Create(Uuid.CreateVersion4(), "Payroll", "Process payroll", "Operations", member, "Author", at).IsSuccess);
        Assert.Null(rules.Revise(1, "Second", "Purpose", "Owner", member, "Author", at.AddMinutes(1)));
        Assert.Null(rules.Revise(2, "Third", "Purpose", "Owner", member, "Author", at.AddMinutes(2)));
        await original.PublishAsync(rules);
        var history = await original.Services.HistoryAsync(tenant, service, TestContext.Current.CancellationToken);
        var facts = history.Facts.ToArray();
        var second = Assert.IsType<ClientServiceRevised>(facts[1]);
        var changed = second with { };
        changed.AttachMetadata(field switch
        {
            "correlation" => second.Metadata with { CorrelationId = Uuid.CreateVersion4() },
            "causation" => second.Metadata with { CausationId = Uuid.CreateVersion4() },
            "execution" => second.Metadata with { ExecutionId = Uuid.CreateVersion4() },
            _ => second.Metadata with { Actor = new ActorAttribution("another-worker", "bdgrz.system") },
        });
        Assert.Equal(second.Metadata.EventId, changed.Metadata.EventId);
        Assert.Equal(second.Metadata.AggregateVersion, changed.Metadata.AggregateVersion);
        facts[1] = changed;
        await using var fixture = new ProductClientServiceFixture(original.Events, new Records(history.Owner.Stream, facts));
        var reached = false;

        // Act
        var failure = await Record.ExceptionAsync(async () =>
        {
            if (execute)
                _ = await fixture.Executor.ExecuteAsync(new ClientService(tenant, service), _ =>
                {
                    reached = true;
                    return AggregateOutcome.Discard(Result.Success);
                }, new RequestDispatchContext(RequestActor.System), CancellationToken.None);
            else
                _ = await fixture.Reader.HydrateAsync(new ClientService(tenant, service), TestContext.Current.CancellationToken);
        });

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
        Assert.False(reached);
    }

    sealed class Records(EventStreamAddress stream, IReadOnlyList<DomainEvent> facts) : IDomainEventReader
    {
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress selected, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct)
        {
            if (selected != stream)
                yield break;
            for (var index = checked((int)fromOffset); index < facts.Count; index++)
            {
                ct.ThrowIfCancellationRequested();
                yield return new DomainEventRecord(stream, facts[index], (ulong)index, EventCursor.Start);
            }
            await Task.CompletedTask;
        }

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            [EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var record in ReadAsync(stream, 0, ct).ConfigureAwait(false))
                yield return record;
        }
    }
}
