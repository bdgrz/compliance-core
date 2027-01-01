using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.History;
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
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class ProfessionalDutyNativeHistoryTests
{
    [Theory]
    [InlineData("payload")]
    [InlineData("event_id")]
    [InlineData("truncate")]
    public async Task ShouldRejectAlternateMiddlePrefixGivenActualHydratedDesignationCut(string fault)
    {
        // Arrange
        await using var host = new IndependenceHost();
        var state = await SeedAsync(host);
        var facts = await FactsAsync(host, state.Owner);
        if (fault == "truncate")
            facts = facts[..^1];
        else if (fault == "event_id")
        {
            var original = (FirmProfessionalDutyDesignationRecorded)facts[3];
            var changed = original with { };
            changed.AttachMetadata(original.Metadata with { EventId = Uuid.CreateVersion4() });
            facts[3] = changed;
        }
        else
        {
            var admission = (ProfessionalDutyChangeAccepted)facts[2];
            var terminal = (FirmProfessionalDutyDesignationRecorded)facts[3];
            var different = admission.Intent with { ContentId = Uuid.CreateVersion4() };
            var admitted = admission with { Intent = different };
            admitted.AttachMetadata(admission.Metadata);
            var completed = terminal with { Intent = different };
            completed.AttachMetadata(terminal.Metadata);
            facts[2] = admitted;
            facts[3] = completed;
        }

        // Act
        var error = await Record.ExceptionAsync(async () => _ = await ProfessionalDutyHistory.ReadAsync(new Records(state.Owner.Stream, facts), state.Owner, TestContext.Current.CancellationToken));

        // Assert
        if (fault == "truncate")
            Assert.IsType<ImmutableContentUnavailableException>(error);
        else
            Assert.IsType<ImmutableContentIntegrityException>(error);
        Assert.Equal(3UL, state.Owner.Revision);
        Assert.Equal(3UL, (await host.HydrateAsync(new FirmProfessionalDutyDesignation(state.User, FirmProfessionalDuty.RuleRatifier, null))).Revision);
    }

    [Fact]
    public async Task ShouldSelectEarlierOriginalReceiptGivenLaterSignedDesignationRefreshes()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var state = await SeedAsync(host);

        // Act
        var selected = await host.HydrateAsync(new FirmProfessionalDutyDesignation(state.User, FirmProfessionalDuty.RuleRatifier,
            null, state.First, state.First));
        var history = await ProfessionalDutyHistory.ReadAsync(host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), selected, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(3UL, selected.Revision);
        Assert.Equal(history.AcceptedFor(state.First), selected.AcceptedFor(state.First));
        Assert.Equal(history.TerminalFor(state.First), selected.TerminalFor(state.First));
        Assert.NotNull(selected.Acceptance.SelectedFact);
        Assert.Equal(6, history.Facts.Count);
        Assert.NotEqual(Assert.IsAssignableFrom<DomainEvent>(selected.Latest).Metadata.EventId,
            selected.TerminalFor(state.First)!.Metadata.EventId);
    }

    static async Task<Seed> SeedAsync(IndependenceHost host)
    {
        var staff = await host.RegisterStaffAsync();
        var designation = Uuid.CreateVersion4();
        Uuid? previous = null;
        Uuid first = default;
        for (var index = 1; index <= 3; index++)
        {
            var signed = ProfessionalDutyAssertionTestIssuer.Issue(designation, staff.UserId, FirmProfessionalDuty.RuleRatifier,
                null, index, "active", previous, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(30));
            Assert.True((await ProfessionalDutyFacts.RecordAsync(host.Provider, signed, staff, staff.Actor, DateTimeOffset.UtcNow)).IsSuccess);
            first = index == 1 ? signed.Evidence.AssertionId : first;
            previous = signed.Evidence.AssertionId;
        }
        return new Seed(staff.UserId, first,
            await host.HydrateAsync(new FirmProfessionalDutyDesignation(staff.UserId, FirmProfessionalDuty.RuleRatifier, null)));
    }

    static async Task<DomainEvent[]> FactsAsync(IndependenceHost host, FirmProfessionalDutyDesignation owner)
    {
        var found = new List<DomainEvent>();
        await foreach (var record in host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>().ReadAsync(owner.Stream, 0))
            found.Add(record.Event);
        return found.ToArray();
    }

    sealed record Seed(Uuid User, Uuid First, FirmProfessionalDutyDesignation Owner);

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
