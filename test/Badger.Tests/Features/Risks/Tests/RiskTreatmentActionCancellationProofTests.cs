using Badger.Tests.Testing;
using Cntryl.Portia.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Processes;
using Badger.Features.Risks.Services;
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
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskTreatmentActionCancellationProofTests
{
    [Theory]
    [InlineData("earlier_admission")]
    [InlineData("earlier_root")]
    [InlineData("wrong_generation")]
    [InlineData("earlier_intent")]
    [InlineData("outside_evidence")]
    [InlineData("unbound_legacy_schema")]
    public async Task ShouldRefuseCancellationWithoutReleasingHeldEvidenceGivenAnotherReviewProof(string mismatch)
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = fixture.Provider;
        var worker = await fixture.SeedMemberAsync();
        var evidence = await fixture.SeedEvidenceAsync(true, worker);
        var added = await fixture.Scenario(fixture.AssessorUserId).When(fixture.AddAction(worker, [evidence], 0), TestContext.Current.CancellationToken).ExpectSuccess();
        var first = await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.AssessorUserId,
            fixture.Submit(added.Value.ActionId, 1, [evidence]));
        await fixture.AssignReviewAsync(first.Value.SubmissionId);
        var firstReview = fixture.ReviewAction(added.Value.ActionId, 2, RiskStates.Reject);
        await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.ApproverUserId, firstReview);
        var second = await PersonalRiskSignoffTransportTests.HttpAsync(provider, fixture.AssessorUserId,
            fixture.Submit(added.Value.ActionId, 4, [evidence]));
        await fixture.AssignReviewAsync(second.Value.SubmissionId);
        var request = fixture.ReviewAction(added.Value.ActionId, 5, RiskStates.Accept);
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var bus = services.GetRequiredService<IRequestBus>();
        var admitted = await bus.DispatchAsync(request,
            new RequestDispatchContext(ProgramManagementServices.Actor(fixture.ApproverUserId),
                new HttpInvocation("PUT", "/synthetic/review", "/synthetic/review", "synthetic")), CancellationToken.None);
        Assert.True(admitted.IsSuccess, admitted.Error?.Message);
        var reader = services.GetRequiredService<IAggregateReader>();
        var action = await reader.HydrateAsync(new RiskTreatmentAction(fixture.TenantId, fixture.ProgramId,
            fixture.RiskId, request.ActionId, selectedReviewRoot: firstReview.CommandId), TestContext.Current.CancellationToken);
        var oldAdmission = action.AcceptedReview(firstReview.CommandId)!;
        var accepted = action.PendingReview!;
        var source = NativeFactReference.Of(action.Stream, accepted);
        var target = RiskActionReviewEffects.EvidenceKey(fixture.TenantId, fixture.ProgramId, evidence);
        var process = ProcessRecord.Start(ProcessKey.ForRoot(RiskActionReviewEffects.ProcessName, request.CommandId,
            source), source, accepted.Operation.Episode, accepted.Intent, [target], DateTimeOffset.UtcNow);
        var acquireId = RiskActionReviewEffects.ReceiverCommandId(source.EventId,
            nameof(AuthorizeEvidenceRequestActionCompletionUse), target, accepted.Operation.Episode);
        var acquire = await RiskActionCompletionReviewProcess.Definition().CreateReceiver(new ProcessStep(process,
            "acquire", nameof(AuthorizeEvidenceRequestActionCompletionUse), target, acquireId), services, CancellationToken.None);
        var held = await bus.DispatchAsync(acquire!, new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(held.IsSuccess, held.Error?.Message);
        Assert.IsType<ReceiverOutcome.Applied>(held.Value);
        var proof = new RiskActionReviewFailureProof(fixture.ProgramId, fixture.RiskId, request.ActionId,
            "The selected source can no longer authorize this review.", evidence, source, request.CommandId,
            accepted.Generation, accepted.Intent);
        proof = mismatch switch
        {
            "earlier_admission" => proof with { Admission = NativeFactReference.Of(action.Stream, oldAdmission) },
            "earlier_root" => proof with { OperationId = firstReview.CommandId },
            "wrong_generation" => proof with { Generation = accepted.Generation + 1 },
            "earlier_intent" => proof with { Intent = oldAdmission.Intent },
            "outside_evidence" => proof with { EvidenceRequestId = Uuid.CreateVersion4() },
            _ => proof,
        };
        var failure = await FindingContent.WriteAsync(services.GetRequiredService<IImmutableContentStore>(),
            fixture.TenantId, mismatch == "unbound_legacy_schema"
                ? "RiskTreatmentActionCompletionReviewCanceled.FailureProof.v1" : RiskContent.FailureSchema,
            proof, CancellationToken.None);
        var command = new AbortRiskTreatmentActionReview(Uuid.CreateVersion4(), request.CommandId, action.Stream,
            accepted.Generation, 0, failure);
        var before = action.CommittedStreamPosition;

        // Act
        var refused = await bus.DispatchAsync(command, new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        var after = await fixture.ActionAsync(request.ActionId);
        var retainedEvidence = await reader.HydrateAsync(new EvidenceRequest(fixture.TenantId, fixture.ProgramId, evidence), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, refused.Error?.Kind);
        Assert.False(refused.Error!.IsTransient);
        Assert.Equal(before, after.CommittedStreamPosition);
        Assert.Equal(accepted.Metadata.EventId, after.PendingReview!.Metadata.EventId);
        Assert.True(retainedEvidence.Uses.HasActiveUse);
    }
}
