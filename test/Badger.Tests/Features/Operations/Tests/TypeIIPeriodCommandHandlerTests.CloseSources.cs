using System.Security.Claims;
using System.Text;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Artifacts.Persistence;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Changes.Rules;
using Badger.Features.Changes.Services;
using Badger.Features.Examinations.Contracts;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Snapshots.Projections;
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
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Readers;
using Badger.Features.Examinations.Readers;
using Badger.Features.Incidents.Readers;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Readers;
using Badger.Features.Remediation.Readers;
using Badger.Features.Retention.Commands;
using Badger.Features.Snapshots.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Operations.Tests;

public sealed partial class TypeIIPeriodCommandHandlerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldDeriveMissingWorkFromNativeSelectionsGivenUnmaterializedOrUnreviewedOccurrences(bool materialized)
    {
        // Arrange
        await using var fixture = new Fixture();
        if (materialized)
            await fixture.SeedCoveredCloseReadyPeriodAsync();
        else
            await fixture.SeedSelectedPeriodAsync();
        var boundaryId = Uuid.CreateVersion4();
        await SeedCloseEngagementAsync(fixture, boundaryId);
        var directory = Path.Combine(Path.GetTempPath(), "bdgrz-close-reconciliation-" + Guid.NewGuid().ToString("N"));
        try
        {
            var artifacts = new LocalArtifactContentStore(new ArtifactContentStoreOptions(directory, new byte[32], ArtifactContentLimits.MaxContentLength), fixture.CloseClock);
            var contributors = TypeIBaselineSourceFamilies.Required.Select(family => new CloseFamily(family, boundaryId)).ToArray();
            var published = new PublishedTypeIBaselinePreviewReader(new TypeIBaselinePreviewReader(contributors), artifacts, fixture.Host.Content);
            var source = new TypeIIPeriodCloseReconciliation(fixture.Reader, fixture.Events, fixture.Host.Content,
                fixture.Host.Services.GetRequiredService<ControlOperationsReader>(), fixture.Host.Services.GetRequiredService<FindingReader>(), published,
                new TypeIIPeriodCloseHistory(fixture.Events, new RestrictedComplianceRecordVisibility(new RecordingPermissionAuthorizer(true)),
                    new SignificantChangeReader(fixture.Reader, fixture.Events, fixture.Host.Content, fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()), fixture.Host.Content, new ComplianceIncidentReader(fixture.Reader, fixture.Events, fixture.Host.Content, fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()), fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()),
                new TypeIIPeriodCloseSourcePublication(artifacts, fixture.Host.Content),
                new RecordedSourceReceiptCutFactory(fixture.Events, fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()));
            var period = await fixture.Periods.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PeriodId, TestContext.Current.CancellationToken);
            var request = await CloseRequestAsync(fixture);
            var operation = RootOperation.Provenance(request.CommandId, nameof(RecordTypeIIPeriodCloseValidation), period.Stream,
                ActorReference.ForMember(fixture.ActorMemberId, "Close validator"), period.Revision, new string('a', 64), fixture.CloseClock.GetUtcNow());

            // Act
            var reconciliation = await source.ReadAsync(period, fixture.Context(request).Actor, fixture.ActorUserId, operation, CancellationToken.None);

            // Assert
            Assert.True(reconciliation.IsSuccess, reconciliation.Error?.Message);
            Assert.Equal(4, reconciliation.Value.MissingWorkIds.Count);
            Assert.Equal(materialized ? 4 : 0, reconciliation.Value.ActualOccurrenceIds.Count);
            Assert.Empty(reconciliation.Value.DuplicateOccurrenceIds);
            Assert.Contains(reconciliation.Value.SourceBlockers, blocker => blocker.Contains("opening", StringComparison.Ordinal));
            Assert.Equal(operation.AcceptedAt, reconciliation.Value.RecordedThrough);
            var manifest = await fixture.Host.Content.ReadJsonAsync<SnapshotSourcePublicationManifest>(fixture.TenantId.ToString(),
                reconciliation.Value.SourceContentManifest!, TestContext.Current.CancellationToken);
            Assert.Equal(operation.AcceptedAt, manifest.RecordedThrough);
            Assert.Equal(fixture.PeriodId, manifest.ClosePeriodId);
            Assert.Equal(request.CommandId, manifest.CloseOperationId);
            Assert.All(contributors, contributor => Assert.Equal(operation.AcceptedAt, contributor.RecordedThrough));
            Assert.All(contributors, contributor => Assert.Equal(fixture.PeriodEnd, contributor.EffectiveOn));
            Assert.Contains(manifest.Sources, item => item.SourceType == "type_ii_native_history" && item.Content.Bytes > 0);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ShouldRequireCurrentRestrictedSourceVisibilityGivenHistoricalChangeIncludedInClose()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedStartedPeriodAsync();
        var change = new SignificantChangeRules(fixture.TenantId, fixture.ProgramId, Uuid.CreateVersion4());
        Assert.Null(change.Record(new SignificantChangeContent(null, null, null, "Restricted change", "Confidential details",
            fixture.PeriodStart, null, fixture.ProposerMemberId, [Uuid.CreateVersion4()], "high", "restricted", []),
            fixture.ProposerMemberId, "Recorder", StartedAt));
        await ChangeSeeds.WriteAsync(fixture.Writer, fixture.Host.Content, change);
        var period = await fixture.Periods.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PeriodId, TestContext.Current.CancellationToken);
        var reader = new TypeIIPeriodCloseHistory(fixture.Events,
            new RestrictedComplianceRecordVisibility(new RecordingPermissionAuthorizer(false)),
            new SignificantChangeReader(fixture.Reader, fixture.Events, fixture.Host.Content, fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()), fixture.Host.Content, new ComplianceIncidentReader(fixture.Reader, fixture.Events, fixture.Host.Content, fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()), fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>());
        var request = await CloseRequestAsync(fixture);

        // Act
        var failure = await Record.ExceptionAsync(() => reader.ReadAsync(period.View!, fixture.Context(request).Actor,
            fixture.CloseClock.GetUtcNow(), CancellationToken.None));

        // Assert
        Assert.IsType<CloseSourceAccessException>(failure);
        Assert.Null(period.View!.CloseValidation);
    }

    static async Task SeedCloseEngagementAsync(Fixture fixture, Uuid boundaryId)
    {
        var engagement = new ExaminationEngagementRules(fixture.TenantId, fixture.ProgramId, fixture.ExaminationId);
        Assert.Null(engagement.Create(new ExaminationEngagementContent("type_i", "Audit Firm", fixture.PeriodStart, null,
            ["security", "availability"], boundaryId, []), fixture.ProposerMemberId, "Engagement manager", StartedAt.AddDays(-4)));
        await ExaminationSeeds.WriteAsync(fixture.Reader, fixture.Writer, fixture.Events, fixture.Host.Content, engagement);
    }

    // Explicit family-reader scaffolding: native occurrence/history reconciliation and physical publication above are production services.
    sealed class CloseFamily(string family, Uuid boundaryId) : ITypeIBaselineSourceContributor
    {
        public string Family => family;
        public DateTimeOffset? RecordedThrough { get; private set; }
        public DateOnly EffectiveOn { get; private set; }
        public ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(ExaminationEngagementView engagement, CancellationToken ct) =>
            ReadAsync(engagement, new TypeIBaselineSourceReadContext(Uuid.Empty, []), ct);
        public ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(ExaminationEngagementView engagement,
            TypeIBaselineSourceReadContext context, CancellationToken ct)
        {
            RecordedThrough = context.RecordedThrough;
            EffectiveOn = engagement.PeriodStart;
            var bytes = Encoding.UTF8.GetBytes("bdgrz.snapshot.source.close_test.v1\0" + family);
            var sha = Convert.ToHexStringLower(SnapshotSourceCapture.HashData(bytes));
            var record = family == "approved_boundary" ? boundaryId : Uuid.CreateVersion5(boundaryId, family);
            return ValueTask.FromResult(Result<TypeIBaselineSourceContribution>.Success(new(Family,
                [new TypeIBaselineSourceReference(family, record, Uuid.CreateVersion5(record, "version"), 1, sha)], [], [])));
        }
    }
}
