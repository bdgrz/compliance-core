using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.History;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.AuditorRequests.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditorRequests.Tests;

public sealed class AuditorRequestReplayCutTests
{
    [Theory]
    [InlineData("payload")]
    [InlineData("event_id")]
    [InlineData("truncate")]
    public async Task ShouldRejectContradictoryRawPrefixGivenActualHydratedRequestCut(string fault)
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var state = await SeedAsync(fixture);
        var facts = await AlternateAsync(fixture, state, fault);
        var split = new Records(state.Owner.Stream, facts);

        // Act
        var error = await Record.ExceptionAsync(async () => _ = await AuditorRequestHistory.ReadAsync(split, state.Owner, TestContext.Current.CancellationToken));

        // Assert
        if (fault == "truncate")
            Assert.IsType<ImmutableContentUnavailableException>(error);
        else
            Assert.IsType<ImmutableContentIntegrityException>(error);
        Assert.Equal(3, state.Owner.Revision);
        Assert.Equal(3, (await fixture.RequestAsync(state.Record.RequestId)).Revision);
    }

    [Fact]
    public async Task ShouldRejectCoherentAlternatePreparedPrefixGivenSameNativeVersionTailAndLatestFact()
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var state = await SeedAsync(fixture);
        var facts = await AlternateAsync(fixture, state, "payload");
        var events = new InMemoryEventStore();
        await events.AppendAsync(state.Owner.Stream, 0, facts, CancellationToken.None);
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddPortia();
        services.AddVerifiedAuditorRequestReader();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var alternateReader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var alternate = await alternateReader.HydrateAsync(new AuditorRequest(fixture.TenantId, fixture.ProgramId,
            state.Record.RequestId), TestContext.Current.CancellationToken);
        var native = new NativeOperationExecutor(fixture.Reader,
            scope.ServiceProvider.GetRequiredService<IAggregateExecutor>(), fixture.Content);
        var handler = ActivatorUtilities.CreateInstance<ReviseAuditorRequestHandler>(fixture.Services, native);
        var command = new ReviseAuditorRequest(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            state.Record.RequestId, 3, "Revised wording", "Exact source scope", "normal",
            new DateOnly(2026, 11, 15), "The append must use its actual prepared native prefix.");

        // Act
        var result = await handler.HandleAsync(fixture.Context(command), CancellationToken.None);
        var after = await alternateReader.HydrateAsync(new AuditorRequest(fixture.TenantId, fixture.ProgramId,
            state.Record.RequestId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(state.Owner.Version, alternate.Version);
        Assert.Equal(state.Owner.CommittedStreamPosition, alternate.CommittedStreamPosition);
        Assert.Equal(state.Owner.Latest, alternate.Latest);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.True(result.Error!.IsTransient);
        Assert.Equal(3, after.Revision);
        Assert.Equal(3, (await fixture.RequestAsync(state.Record.RequestId)).Revision);
    }

    [Fact]
    public async Task ShouldPreserveCapturedEarlierCutGivenLegitimateLaterCommentAppend()
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var state = await SeedAsync(fixture);
        var captured = state.Owner;
        var later = new RecordAuditorRequestComment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            state.Record.RequestId, "A legitimate later append.", "internal", captured.Revision);
        Assert.True((await fixture.Handler<RecordAuditorRequestCommentHandler>().HandleAsync(fixture.Context(later),
            CancellationToken.None)).IsSuccess);

        // Act
        var history = await AuditorRequestHistory.ReadAsync(fixture.Events, captured, TestContext.Current.CancellationToken);
        var current = await fixture.RequestAsync(state.Record.RequestId);

        // Assert
        Assert.Equal(3, history.Facts.Count);
        Assert.Equal(2, history.Comments.Count);
        Assert.Equal(3, captured.Revision);
        Assert.Equal(4, current.Revision);
    }

    static async Task<Seed> SeedAsync(AuditorRequestFixture fixture)
    {
        await fixture.SeedMemberAsync(fixture.UserId);
        var record = fixture.NewRecordCommand();
        Assert.True((await fixture.Handler<RecordAuditorRequestHandler>().HandleAsync(fixture.Context(record),
            CancellationToken.None)).IsSuccess);
        var middle = new RecordAuditorRequestComment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            record.RequestId, "The original intermediate contribution.", "internal", 1);
        Assert.True((await fixture.Handler<RecordAuditorRequestCommentHandler>().HandleAsync(fixture.Context(middle),
            CancellationToken.None)).IsSuccess);
        var last = new RecordAuditorRequestComment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            record.RequestId, "An unchanged final native fact.", "internal", 2);
        Assert.True((await fixture.Handler<RecordAuditorRequestCommentHandler>().HandleAsync(fixture.Context(last),
            CancellationToken.None)).IsSuccess);
        var owner = await fixture.RequestAsync(record.RequestId);
        var facts = new List<DomainEvent>();
        await foreach (var item in fixture.Events.ReadAsync(owner.Stream, 0, CancellationToken.None))
            facts.Add(item.Event);
        return new Seed(record, middle, owner, facts.ToArray());
    }

    static async Task<DomainEvent[]> AlternateAsync(AuditorRequestFixture fixture, Seed state, string fault)
    {
        var facts = state.Facts.ToArray();
        if (fault == "truncate")
            return facts[..^1];
        var original = (AuditorCommentAdmitted)facts[1];
        var changed = original with { };
        if (fault == "event_id")
            changed.AttachMetadata(original.Metadata with { EventId = Uuid.CreateVersion4() });
        else
        {
            var command = state.Middle with { Body = "A different coherent intermediate contribution." };
            var operation = original.Operation with { AuthoredIntentSha256 = AuditorCommands.Digest(command) };
            var old = await fixture.ReadAsync<ChildAdmissionIntent>(original.Intent);
            var authored = await AuditorContent.WriteAsync(fixture.Content, fixture.TenantId, AuditorContent.CommentSchema,
                new AuditorCommentContent(fixture.ProgramId, state.Record.RequestId, command.CommentId, command.Body,
                    command.Compartment, fixture.MemberId, operation.Actor.Display, operation.AcceptedAt), CancellationToken.None);
            var intent = await AuditorContent.WriteAsync(fixture.Content, fixture.TenantId, ChildAdmissionIntent.Schema,
                old with { Header = AuditorContent.Header(operation, operation.AcceptedAt), CanonicalAuthoredContent = authored },
                CancellationToken.None);
            changed = original with { Intent = intent, Operation = operation };
            changed.AttachMetadata(original.Metadata);
        }
        facts[1] = changed;
        return facts;
    }

    sealed record Seed(RecordAuditorRequest Record, RecordAuditorRequestComment Middle, AuditorRequest Owner,
        DomainEvent[] Facts);

    sealed class Records(EventStreamAddress stream, DomainEvent[] facts) : IDomainEventReader
    {
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress address, ulong fromOffset,
            CancellationToken ct = default) => Enumerate(address, fromOffset, ct);
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            CancellationToken ct = default) => Enumerate(stream, 0, ct);
        async IAsyncEnumerable<DomainEventRecord> Enumerate(EventStreamAddress address, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            if (address != stream)
                yield break;
            for (var index = fromOffset; index < (ulong)facts.Length; index++)
            {
                ct.ThrowIfCancellationRequested();
                yield return new DomainEventRecord(stream, facts[index], index, EventCursor.Start);
            }
        }
    }
}
