using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Artifacts.Persistence;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Changes.Services;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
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
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Changes.Readers;
using Badger.Features.Examinations.Readers;
using Badger.Features.Incidents.Readers;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Readers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Readers;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Operations.Tests;

public sealed partial class TypeIIPeriodCommandHandlerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldHonorAuthenticatedOperatingReceiptGivenContradictoryAcceptedTimestamp(bool lateCommit)
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedSelectedPeriodAsync();
        var boundary = Uuid.CreateVersion4();
        await SeedCloseEngagementAsync(fixture, boundary);
        var period = await fixture.Periods.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PeriodId, TestContext.Current.CancellationToken);
        var request = await CloseRequestAsync(fixture);
        var operation = RootOperation.Provenance(request.CommandId, nameof(RecordTypeIIPeriodCloseValidation), period.Stream,
            ActorReference.ForMember(fixture.ActorMemberId, "Close validator"), period.Revision, new string('a', 64),
            fixture.CloseClock.GetUtcNow());
        var broker = Assert.IsType<ReceiptTrackingEventStore>(fixture.Host.Services.GetRequiredService<IEventStore>());
        broker.Clock = new FixedTimeProvider(operation.AcceptedAt.AddMilliseconds(lateCommit ? 1 : -1));
        var declaredAt = lateCommit ? StartedAt : operation.AcceptedAt.AddMilliseconds(1);
        var previous = await ControlOperatingSeed.CurrentPlanAsync(fixture.Host.Provider, fixture.TenantId,
            fixture.ProgramId, fixture.ControlId);
        var pending = await ControlOperatingSeed.ProposeAsync(fixture.Host.Provider, fixture.TenantId, fixture.ProgramId,
            fixture.ControlId, fixture.ControlVersionId, previous.ExpectedEvidence, Uuid.CreateVersion4(), previous.Owner,
            previous.BackupOwner, previous.ReviewerMemberId, previous.Cadence, previous.EffectiveFrom.AddDays(1),
            "Declared and committed source clocks differ.", fixture.ProposerMemberId, "Source preparer", declaredAt);
        var directory = Path.Combine(Path.GetTempPath(), "bdgrz-operating-close-receipt-" + Guid.NewGuid().ToString("N"));
        try
        {
            var artifacts = new LocalArtifactContentStore(new ArtifactContentStoreOptions(directory, new byte[32],
                ArtifactContentLimits.MaxContentLength), fixture.CloseClock);
            var families = new PublishedTypeIBaselinePreviewReader(new TypeIBaselinePreviewReader(
                TypeIBaselineSourceFamilies.Required.Select(family => new CloseFamily(family, boundary)).ToArray()), artifacts,
                fixture.Host.Content);
            var history = new TypeIIPeriodCloseHistory(fixture.Events,
                new RestrictedComplianceRecordVisibility(new RecordingPermissionAuthorizer(true)),
                new SignificantChangeReader(fixture.Reader, fixture.Events, fixture.Host.Content,
                    fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()), fixture.Host.Content,
                new Badger.Features.Incidents.Readers.ComplianceIncidentReader(fixture.Reader, fixture.Events, fixture.Host.Content,
                    fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()),
                fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>());
            var source = new TypeIIPeriodCloseReconciliation(fixture.Reader, fixture.Events, fixture.Host.Content,
                fixture.Host.Services.GetRequiredService<ControlOperationsReader>(), fixture.Host.Services.GetRequiredService<FindingReader>(),
                families, history, new TypeIIPeriodCloseSourcePublication(artifacts, fixture.Host.Content),
                new RecordedSourceReceiptCutFactory(fixture.Events, broker));

            // Act
            var result = await source.ReadAsync(period, fixture.Context(request).Actor, fixture.ActorUserId,
                operation, CancellationToken.None);
            var retained = await fixture.Periods.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PeriodId, TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(!lateCommit, result.IsSuccess);
            if (lateCommit)
            {
                Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
                Assert.True(result.Error!.IsTransient);
            }
            else
            {
                Assert.Equal(operation.AcceptedAt, result.Value.RecordedThrough);
                Assert.NotNull(result.Value.SourceContentManifest);
            }
            Assert.Equal(declaredAt, pending.ProposedAt);
            Assert.Null(retained.View!.CloseValidation);
            Assert.Equal(period.Owner.CommittedStreamPosition, retained.Owner.CommittedStreamPosition);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
