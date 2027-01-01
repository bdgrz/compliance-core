using System.Text;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Content.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Operations.Tests;

public sealed class TypeIICalendarNativeHistoryTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task ShouldRejectUnprovenTerminalMembershipOrAbsenceGivenDamagedCalendarHistoryHead(bool unavailable, bool absent)
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var closed = await fixture.StartPeriodAsync();
        await fixture.FreezeCloseAsync(closed);
        await fixture.Host.ReleaseAsync<ObservationPeriodCloseFrozen>(fixture.StreamOf(closed));
        var current = await fixture.CalendarAsync();
        var head = current.Authority.ReleasedHistory!;
        var pending = await fixture.AcceptOpeningAsync(Uuid.CreateVersion4());
        var period = await fixture.PeriodAsync(pending);
        var accepted = period.AcceptedFor(pending)!;
        var intentReference = TypeIIPeriod.IntentOf(accepted)!;
        var intent = await fixture.Host.Content.ReadJsonAsync<TypeIIRangeIntent>(fixture.TenantId.ToString(), intentReference, TestContext.Current.CancellationToken);
        var commandId = TypeIIRangeEffects.ReceiverCommandId(accepted.Metadata.EventId, nameof(AcquireTypeIIPeriodRange), intent.Header.Episode);
        var command = new AcquireTypeIIPeriodRange(commandId, NativeFactReference.Of(period.Owner.Stream, accepted),
            fixture.CalendarStream, pending, TypeIIRangeEffects.Generation, null, intentReference, pending, intent.OldRange, intent.NewRange);
        await DamageAsync(fixture.Host.Services.GetRequiredService<IKvClient>(), fixture.TenantId.ToString(), head, unavailable);

        // Act
        Result<ReceiverOutcome>? acquisition = null;
        Exception? failure = null;
        if (absent)
            acquisition = await fixture.Host.Services.GetRequiredService<TypeIIRangeReceivers>().AcquireAsync(
                new RequestDispatchContext(RequestActor.System), command, CancellationToken.None);
        else
            failure = await Record.ExceptionAsync(async () =>
                await fixture.Host.Calendars.ReadAsync(fixture.TenantId, fixture.ProgramId, [closed], ct: TestContext.Current.CancellationToken));
        var after = await fixture.CalendarAsync();
        var facts = await fixture.Host.EventsAsync<DomainEvent>(fixture.CalendarStream);

        // Assert
        if (absent)
        {
            var outcome = Assert.IsType<Result<ReceiverOutcome>>(acquisition);
            Assert.False(outcome.IsSuccess);
            Assert.Equal(RequestErrorKind.Conflict, outcome.Error?.Kind);
            Assert.Equal(unavailable, outcome.Error!.IsTransient);
        }
        else if (unavailable)
            Assert.IsType<ImmutableContentUnavailableException>(failure);
        else
            Assert.IsType<ImmutableContentIntegrityException>(failure);
        Assert.Equal(current.Revision, after.Revision);
        Assert.Equal(current.Owner.NativeSequence, after.Owner.NativeSequence);
        Assert.Equal(current.Owner.CurrentAuthority, after.Owner.CurrentAuthority);
        Assert.Empty(after.History);
        Assert.Empty(after.Reservations);
        Assert.Equal(3, facts.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldReplayActualAcquisitionBeforeImmutableCurrentReadGivenDamagedLaterCalendarAuthority(bool unavailable)
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var root = await fixture.StartPeriodAsync();
        var period = await fixture.PeriodAsync(root);
        var accepted = period.AcceptedFor(root)!;
        var intentReference = TypeIIPeriod.IntentOf(accepted)!;
        var intent = await fixture.Host.Content.ReadJsonAsync<TypeIIRangeIntent>(fixture.TenantId.ToString(), intentReference, TestContext.Current.CancellationToken);
        var commandId = TypeIIRangeEffects.ReceiverCommandId(accepted.Metadata.EventId, nameof(AcquireTypeIIPeriodRange), intent.Header.Episode);
        var command = new AcquireTypeIIPeriodRange(commandId, NativeFactReference.Of(period.Stream, accepted), fixture.CalendarStream,
            root, TypeIIRangeEffects.Generation, null, intentReference, root, intent.OldRange, intent.NewRange);
        var calendar = await fixture.CalendarAsync(root);
        var source = calendar.Find(root)!.AuthorizedFact!;
        Assert.Equal(commandId, source.Operation.LogicalId);
        await DamageAsync(fixture.Host.Services.GetRequiredService<IKvClient>(), fixture.TenantId.ToString(), calendar.Owner.CurrentAuthority!, unavailable);

        // Act
        var result = await fixture.Host.Services.GetRequiredService<TypeIIRangeReceivers>().AcquireAsync(
            new RequestDispatchContext(RequestActor.System), command, CancellationToken.None);
        var owner = await fixture.Host.Reader.HydrateAsync(new TypeIIObservationCalendar(fixture.TenantId, fixture.ProgramId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var replay = Assert.IsType<ReceiverOutcome.Replayed>(result.Value);
        Assert.Equal(NativeFactReference.Of(fixture.CalendarStream, source), replay.Fact);
        Assert.Equal(calendar.Owner.NativeSequence, owner.NativeSequence);
        Assert.Equal(calendar.Owner.CurrentAuthority, owner.CurrentAuthority);
        Assert.Equal(2, (await fixture.Host.EventsAsync<DomainEvent>(fixture.CalendarStream)).Count);
    }

    [Fact]
    public async Task ShouldRefuseUnprovenAbsenceAtNativeAppendGivenTruncatedTerminalEvidence()
    {
        // Arrange
        await using var fixture = new TypeIIRangeFixture();
        var closed = await fixture.StartPeriodAsync();
        await fixture.FreezeCloseAsync(closed);
        await fixture.Host.ReleaseAsync<ObservationPeriodCloseFrozen>(fixture.StreamOf(closed));
        var pending = await fixture.AcceptOpeningAsync(Uuid.CreateVersion4());
        var period = await fixture.PeriodAsync(pending);
        var accepted = period.AcceptedFor(pending)!;
        var intentReference = TypeIIPeriod.IntentOf(accepted)!;
        var intent = await fixture.Host.Content.ReadJsonAsync<TypeIIRangeIntent>(fixture.TenantId.ToString(), intentReference, TestContext.Current.CancellationToken);
        var commandId = TypeIIRangeEffects.ReceiverCommandId(accepted.Metadata.EventId, nameof(AcquireTypeIIPeriodRange), intent.Header.Episode);
        var operation = TypeIIRangeEffects.Child(commandId, nameof(AcquireTypeIIPeriodRange), accepted.Metadata.EventId,
            intent, fixture.CalendarStream, TypeIIRangeFixture.StartedAt);
        var selected = await fixture.Host.Calendars.ReadAsync(fixture.TenantId, fixture.ProgramId, [pending], ct: TestContext.Current.CancellationToken);
        Assert.True(selected.Rules.Authorize(operation, intentReference, pending, intent.OperationKind, intent.NewRange, null).IsSuccess);
        var prepared = await TypeIICalendarContent.FreezeAsync(fixture.Host.Content, selected, selected.Rules, TestContext.Current.CancellationToken);
        Assert.NotEmpty(prepared.History);
        var owner = selected.Owner;
        var revision = owner.Revision;

        // Act
        var outcome = owner.Append(TypeIICalendarContent.Fact(prepared), prepared with { History = [] }, owner.NativeSequence, owner.CommittedStreamPosition);
        var persisted = await fixture.CalendarAsync(pending);

        // Assert
        Assert.False(outcome.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, outcome.Error?.Kind);
        Assert.False(outcome.Error!.IsTransient);
        Assert.Equal(revision, owner.Revision);
        Assert.Empty(new AggregateScenario<TypeIIObservationCalendar>(owner).PendingEvents);
        Assert.Null(persisted.Find(pending));
        Assert.Equal(revision, persisted.Revision);
        Assert.Equal(3, (await fixture.Host.EventsAsync<DomainEvent>(fixture.CalendarStream)).Count);
    }

    static async Task DamageAsync(IKvClient client, string realm, ImmutableContentRef reference,
        bool unavailable)
    {
        var hex = reference.ContentId.ToString().Replace("-", "", StringComparison.Ordinal).ToLowerInvariant();
        await using var transaction = await client.BeginAsync($"kv://bdgrz/immutable-content/{realm}-{hex[..2]}", KvMode.ReadWrite);
        if (unavailable)
            await transaction.DeleteAsync(Encoding.UTF8.GetBytes($"m/{hex}"));
        else
        {
            var key = Encoding.UTF8.GetBytes($"c/{hex}/000000");
            var stored = await transaction.GetAsync(key);
            var bytes = stored switch
            {
                KvFound found => found.Value.ToArray(),
                KvNotFound => throw new InvalidOperationException("The immutable content chunk was not stored."),
            };
            bytes[0] ^= 1;
            await transaction.PutAsync(key, bytes);
        }
        await transaction.CommitAsync(KvDurability.Sync);
    }
}
