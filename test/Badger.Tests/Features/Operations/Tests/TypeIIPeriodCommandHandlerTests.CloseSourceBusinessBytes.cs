using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Models;
using Badger.Features.Artifacts.Persistence;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Changes.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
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
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Changes.Readers;
using Badger.Features.Examinations.Readers;
using Badger.Features.Incidents.Readers;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Readers;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Operations.Tests;

public sealed partial class TypeIIPeriodCommandHandlerTests
{
    [Fact]
    public async Task ShouldArchiveExactOperatingBodiesGivenProductionNativeCloseReconciliation()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedCoveredCloseReadyPeriodAsync();
        var operating = fixture.Host.Services.GetRequiredService<ControlOperationsReader>();
        var recorded = (await operating.ReadAsync(fixture.TenantId, fixture.ProgramId, CancellationToken.None))
            .ReadRecordedOccurrences(fixture.ControlId)[0];
        var plan = await ControlOperatingSeed.CurrentPlanAsync(fixture.Host.Provider, fixture.TenantId,
            fixture.ProgramId, fixture.ControlId);
        var attested = await ControlOperatingSeed.AttestAsync(fixture.Host.Provider, recorded, plan,
            new AttestationInput("complete", StartedAt, recorded.PeriodStart, recorded.PeriodEnd,
                "Operating close evidence narrative.", null,
                [new EvidenceReference(0, "external", "operating-ticket", "Operating evidence ticket", "unresolved")],
                plan.Owner), fixture.ControlOwnerId, "Operator", StartedAt);
        await ControlOperatingSeed.ReviewAsync(fixture.Host.Provider, attested, "approved", [],
            fixture.ReviewerMemberId, "Reviewer", StartedAt.AddHours(1));
        var boundary = Uuid.CreateVersion4();
        await SeedCloseEngagementAsync(fixture, boundary);
        var directory = Directory.CreateTempSubdirectory("bdgrz-operating-close-archive-").FullName;
        try
        {
            var artifacts = new LocalArtifactContentStore(new ArtifactContentStoreOptions(directory, null,
                ArtifactContentLimits.MaxContentLength), fixture.CloseClock);
            var families = new PublishedTypeIBaselinePreviewReader(new TypeIBaselinePreviewReader(
                TypeIBaselineSourceFamilies.Required.Select(family => new CloseFamily(family, boundary)).ToArray()),
                artifacts, fixture.Host.Content);
            var publisher = new TypeIIPeriodCloseSourcePublication(artifacts, fixture.Host.Content);
            var history = new TypeIIPeriodCloseHistory(fixture.Events,
                new RestrictedComplianceRecordVisibility(new RecordingPermissionAuthorizer(true)),
                new SignificantChangeReader(fixture.Reader, fixture.Events, fixture.Host.Content,
                    fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()), fixture.Host.Content,
                new Badger.Features.Incidents.Readers.ComplianceIncidentReader(fixture.Reader, fixture.Events, fixture.Host.Content,
                    fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()),
                fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>());
            var reconciliation = new TypeIIPeriodCloseReconciliation(fixture.Reader, fixture.Events, fixture.Host.Content, operating,
                fixture.Host.Services.GetRequiredService<FindingReader>(), families, history, publisher,
                new RecordedSourceReceiptCutFactory(fixture.Events, fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()));
            var period = await fixture.Periods.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PeriodId, TestContext.Current.CancellationToken);
            var request = await CloseRequestAsync(fixture);
            var operation = RootOperation.Provenance(request.CommandId, nameof(RecordTypeIIPeriodCloseValidation),
                period.Stream, ActorReference.ForMember(fixture.ActorMemberId, "Close validator"), period.Revision,
                new string('a', 64), fixture.CloseClock.GetUtcNow());
            var captured = await reconciliation.ReadAsync(period, fixture.Context(request).Actor, fixture.ActorUserId,
                operation, CancellationToken.None);
            Assert.True(captured.IsSuccess, captured.Error?.Message);
            var publication = await publisher.ReadAsync(period.View!, captured.Value.SourceContentManifest!, CancellationToken.None);
            var source = Assert.Single(publication.Sources, value => value.SourceType == "type_ii_native_history");
            var selected = new AuditPackageSelectionEntry("period", "operating", source.SourceType, source.RecordId,
                source.Version, source.Content.FileExtension, source.LogicalSha256, source.Content.Bytes,
                "product_calculated", source.VersionId, source.Content);
            var manifest = new AuditPackageManifestView(fixture.TenantId, fixture.ProgramId, Uuid.CreateVersion4(),
                Uuid.CreateVersion4(), 1, Uuid.CreateVersion4(), new string('c', 64), [fixture.PeriodId],
                [new AuditPackageManifestEntryView(selected, "period/operating." + selected.Extension)],
                new string('a', 64), operation.AcceptedAt);

            // Act
            var built = await new AuditPackageArchiveBuilder(artifacts).BuildAsync(fixture.TenantId, manifest,
                CancellationToken.None);
            Assert.True(built.IsSuccess, built.Error?.Message);
            await using var archive = await artifacts.OpenVerifiedAsync(new ArtifactContentReference(fixture.TenantId,
                built.Value.ArchiveSha256!, built.Value.ArchiveBytes!.Value), TestContext.Current.CancellationToken);
            using var zip = new ZipArchive(archive!, ZipArchiveMode.Read);
            var entry = Assert.Single(zip.Entries);
            await using var payload = entry.Open();
            using var envelope = await JsonDocument.ParseAsync(payload, cancellationToken: TestContext.Current.CancellationToken);
            var proof = Convert.FromBase64String(envelope.RootElement.GetProperty("source_base64").GetString()!);
            var recovered = new List<string>();
            foreach (var blob in envelope.RootElement.GetProperty("content_blobs").EnumerateArray())
            {
                var reference = blob.GetProperty("reference").Deserialize(ComplianceCoreJsonContext.Default.ImmutableContentRef)!;
                var bytes = Convert.FromBase64String(blob.GetProperty("base64").GetString()!);
                Assert.Equal(reference.Bytes, bytes.LongLength);
                Assert.Equal(reference.Sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
                Assert.Equal((await fixture.Host.Content.ReadVerifiedAsync(fixture.TenantId.ToString(), reference, TestContext.Current.CancellationToken)).ToArray(), bytes);
                recovered.Add(Encoding.UTF8.GetString(bytes));
            }

            // Assert
            Assert.Equal(source.LogicalSha256, Convert.ToHexStringLower(SHA256.HashData(proof)));
            Assert.StartsWith("bdgrz.snapshot.source.type_ii_close_native_history.v1\0", Encoding.UTF8.GetString(proof), StringComparison.Ordinal);
            Assert.Equal(source.LogicalSha256, envelope.RootElement.GetProperty("logical_content_sha256").GetString());
            Assert.Equal("application/vnd.bdgrz.type-ii-close-snapshot-source.v1+json", source.Content.MediaType);
            Assert.Equal(source.Content.Bytes, entry.Length);
            Assert.Contains(recovered, value => value.Contains("Operate quarterly.", StringComparison.Ordinal));
            Assert.Contains(recovered, value => value.Contains("Dated review record", StringComparison.Ordinal));
            Assert.Contains(recovered, value => value.Contains("Operating close evidence narrative.", StringComparison.Ordinal));
            Assert.Contains(recovered, value => value.Contains("Operating evidence ticket", StringComparison.Ordinal));
            Assert.Contains(recovered, value => value.Contains("Checked independently.", StringComparison.Ordinal));
            Assert.DoesNotContain("Operating close evidence narrative.", Encoding.UTF8.GetString(proof), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
