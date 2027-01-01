using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class FindingCancellationProofBindingTests
{
    [Fact]
    public async Task ShouldPreserveLaterPendingClosureAndHeldSourcesGivenEarlierUnboundFailureProof()
    {
        // Arrange: resolved work is admitted for closure, but its completer's self-review causes a bound refusal.
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await fixture.RaiseFindingAsync(fixture.OwnerMemberId);
        finding = await fixture.AddActionAsync(finding, fixture.OwnerMemberId, fixture.Today.AddDays(7));
        var actionId = Assert.Single(finding.CorrectiveActions).ActionId;
        finding = await fixture.CompleteActionAsync(fixture.ApproverUserId, finding, actionId);
        var first = fixture.Close(finding);
        await PersonalReadinessClosureTransportTests.CloseHttpAsync(provider, fixture.ApproverUserId, first);
        Assert.Equal(ProcessState.Completed, (await fixture.RunClosureAsync(finding.FindingId, first.CommandId)).State);
        var firstOwner = await fixture.FindingStreamAsync(finding.FindingId, first.CommandId);
        var firstCanceled = Assert.IsType<FindingClosureCanceled>(firstOwner.TerminalClosure(first.CommandId));
        var bound = await fixture.Content.ReadJsonAsync<FindingClosureFailureProof>(fixture.TenantId.ToString(),
            firstCanceled.SourceProofs!, TestContext.Current.CancellationToken);
        Assert.Equal(first.CommandId, bound.RootOperationId);
        Assert.Equal(actionId, bound.ActionId);
        Assert.Contains("resolution author", bound.Reason, StringComparison.Ordinal);
        finding = await fixture.GetFindingAsync(finding.FindingId);
        var later = fixture.Close(finding);
        await PersonalReadinessClosureTransportTests.CloseHttpAsync(provider, fixture.LeadUserId, later);
        var process = await fixture.StartClosureAsync(finding.FindingId, later.CommandId);
        var acquire = await fixture.ClosureStepAsync(process, "acquire", nameof(AuthorizeCorrectiveActionFindingClosureUse),
            Assert.Single(process.Targets));
        Assert.IsType<ReceiverOutcome.Applied>((await fixture.SendReceiverAsync(acquire)).Value);
        var held = await fixture.ActionAsync(finding.FindingId, actionId);
        Assert.True(held.Uses.HasActiveUse);
        // This is the actual old four-field proof shape. It has no binding to the earlier root or admission.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            program_id = fixture.ProgramId.ToString(),
            finding_id = finding.FindingId.ToString(),
            reason = "The earlier completer could not verify their own work.",
            action_id = actionId.ToString(),
        });
        var oldProof = await fixture.Content.WriteVerifiedAsync(fixture.TenantId.ToString(), Uuid.CreateVersion4(),
            FindingContent.FailureSchema, "application/json", bytes, TestContext.Current.CancellationToken);
        var stream = await fixture.FindingStreamAsync(finding.FindingId);
        var abort = new AbortFindingClosure(Uuid.CreateVersion4(), later.CommandId, stream.Stream,
            stream.Generation, 0, oldProof);

        // Act
        var refused = await fixture.SendReceiverAsync(abort);
        var after = await fixture.FindingStreamAsync(finding.FindingId);
        var stillHeld = await fixture.ActionAsync(finding.FindingId, actionId);

        // Assert
        Assert.False(refused.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, refused.Error!.Kind);
        Assert.False(refused.Error.IsTransient);
        Assert.Equal(later.CommandId, after.PendingClosure!.Operation.RootOperationId);
        Assert.Equal(stream.Version, after.Version);
        Assert.True(stillHeld.Uses.HasActiveUse);
        Assert.Equal(held.Version, stillHeld.Version);
    }
}
