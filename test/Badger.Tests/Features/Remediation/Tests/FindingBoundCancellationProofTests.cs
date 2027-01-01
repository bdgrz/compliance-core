using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Services;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Content.Persistence;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class FindingBoundCancellationProofTests
{
    [Theory]
    [InlineData("admission_event")]
    [InlineData("admission_version")]
    [InlineData("root")]
    [InlineData("generation")]
    [InlineData("intent")]
    [InlineData("foreign_action")]
    public async Task ShouldKeepExactPendingClosureGivenFailureProofSubstitution(string changed)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        var finding = await FindingTests.RaiseWithCompletedActionAsync(fixture);
        var close = fixture.Close(finding);
        await PersonalReadinessClosureTransportTests.CloseHttpAsync(provider, fixture.ApproverUserId, close);
        var owner = await fixture.FindingStreamAsync(finding.FindingId, close.CommandId);
        var accepted = owner.PendingClosure!;
        var proof = new FindingClosureFailureProof(fixture.ProgramId, finding.FindingId, "A source refused.",
            finding.CorrectiveActions[0].ActionId, NativeFactReference.Of(owner.Stream, accepted), accepted.Intent,
            close.CommandId, accepted.Generation);
        proof = changed switch
        {
            "admission_event" => proof with { Admission = proof.Admission with { EventId = Uuid.CreateVersion4() } },
            "admission_version" => proof with { Admission = proof.Admission with { AggregateVersion = proof.Admission.AggregateVersion + 1 } },
            "root" => proof with { RootOperationId = Uuid.CreateVersion4() },
            "generation" => proof with { Generation = proof.Generation + 1 },
            "intent" => proof with { Intent = NativeFacts.Ref(ClosureIntent.Schema) },
            "foreign_action" => proof with { ActionId = Uuid.CreateVersion4() },
            _ => throw new InvalidOperationException("Unknown proof substitution."),
        };
        var reference = await fixture.Content.WriteJsonAsync(fixture.TenantId.ToString(), Uuid.CreateVersion4(),
            FindingContent.FailureSchema, proof, TestContext.Current.CancellationToken);

        // Act
        var refused = await fixture.SendReceiverAsync(new AbortFindingClosure(Uuid.CreateVersion4(), close.CommandId,
            owner.Stream, accepted.Generation, 0, reference));
        var after = await fixture.FindingStreamAsync(finding.FindingId);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, refused.Error?.Kind);
        Assert.False(refused.Error!.IsTransient);
        Assert.Equal(owner.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Equal(accepted.Metadata.EventId, after.PendingClosure!.Metadata.EventId);
    }
}
