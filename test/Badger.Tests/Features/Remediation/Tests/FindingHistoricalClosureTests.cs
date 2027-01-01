using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.History;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class FindingHistoricalClosureTests
{
    [Fact]
    public async Task ShouldResolveOriginalClosedGenerationGivenNewerClosureIsPending()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await FindingTests.RaiseWithCompletedActionAsync(fixture);
        var first = fixture.Close(finding);
        await PersonalReadinessClosureTransportTests.CloseHttpAsync(provider, fixture.ApproverUserId, first);
        var original = await fixture.StartClosureAsync(finding.FindingId, first.CommandId);
        await fixture.RunClosureAsync(finding.FindingId, first.CommandId);
        var closed = await fixture.GetFindingAsync(finding.FindingId);
        var reopened = await fixture.AsAsync(fixture.LeadUserId, new ReopenFinding(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, finding.FindingId, closed.Revision, "A later recurrence needs verification."));
        var later = fixture.Close(reopened);
        await PersonalReadinessClosureTransportTests.CloseHttpAsync(provider, fixture.ApproverUserId, later);
        var lateAcquire = (AuthorizeCorrectiveActionFindingClosureUse)await fixture.ClosureStepAsync(original, "acquire",
            nameof(AuthorizeCorrectiveActionFindingClosureUse), Assert.Single(original.Targets));
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var owner = await reader.HydrateAsync(new FindingAggregate(fixture.TenantId, fixture.ProgramId,
            finding.FindingId, selectedClosureRoot: first.CommandId), TestContext.Current.CancellationToken);
        var before = owner.CommittedStreamPosition;

        // Act
        var historical = await FindingHistory.ReadAsync(scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), owner, TestContext.Current.CancellationToken);
        var refused = await fixture.SendReceiverAsync(lateAcquire with { CommandId = Uuid.CreateVersion4() });
        var after = await fixture.FindingStreamAsync(finding.FindingId);

        // Assert
        Assert.Equal(original.Source, NativeFactReference.Of(owner.Stream, owner.AcceptedClosure(first.CommandId)!));
        Assert.IsType<FindingClosedV2>(owner.TerminalClosure(first.CommandId));
        Assert.Single(historical.ClosureHistory);
        Assert.NotNull(historical.AcceptedClosure(later.CommandId));
        Assert.Equal(later.CommandId, owner.PendingClosure!.Operation.RootOperationId);
        Assert.IsType<ReceiverOutcome.Superseded>(refused.Value);
        Assert.Equal(before, after.CommittedStreamPosition);
        Assert.Equal(later.CommandId, after.PendingClosure!.Operation.RootOperationId);
        Assert.Null(after.Closed);
    }
}
