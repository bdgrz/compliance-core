using Microsoft.Extensions.DependencyInjection;
using Badger.Tests.Testing;
using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Models;
using Badger.Features.Artifacts.Persistence;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Changes.Rules;
using Badger.Features.Changes.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Persistence;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Projections;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Readers;
using Badger.Features.Examinations.Commands;
using Badger.Features.Examinations.Readers;
using Badger.Features.Incidents.Readers;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Operations.Tests;

public sealed partial class TypeIIPeriodCommandHandlerTests
{
    [Fact]
    public Task ShouldArchiveExactPublishedNativeCloseSourceGivenReconciliationApprovalAndFreeze() => ArchiveAsync(includeChange: false);

    [Fact]
    public Task ShouldArchiveExactVerifiedChangeBodiesGivenNativeCloseHistoryWithGovernedReferences() => ArchiveAsync(includeChange: true);

    [Fact]
    public Task ShouldArchiveExactVerifiedIncidentComponentsGivenNativeCloseHistoryWithGovernedReferences() => ArchiveAsync(includeChange: false, includeIncident: true);

    static async Task ArchiveAsync(bool includeChange, bool includeIncident = false)
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.RegisterActorAsync();
        await fixture.SeedCoveredCloseReadyPeriodAsync();
        SignificantChangeRules? change = null;
        ComplianceIncidentRules? incident = null;
        if (includeChange)
        {
            change = new SignificantChangeRules(fixture.TenantId, fixture.ProgramId, Uuid.CreateVersion4());
            Assert.Null(change.Record(new SignificantChangeContent(null, null, null, "Exact source-byte history", "A governed change body in the close archive.",
                fixture.PeriodStart, null, fixture.ProposerMemberId, Enumerable.Range(0, 1000).Select(index => Uuid.CreateVersion5(change.Id, "system:" + index)).ToArray(),
                "high", "confidential", []), fixture.ProposerMemberId, "Recorder", StartedAt));
            Assert.Null(change.Assess(1, new SignificantChangeImpactContent("not_significant", "No key boundary or control changes.",
                false, false, false, false, ["other"], [], [], [], [], [], false), fixture.ActorMemberId, "Assessor", StartedAt.AddHours(1)));
            await ChangeSeeds.WriteAsync(fixture.Writer, fixture.Host.Content, change);
        }
        if (includeIncident)
        {
            incident = new ComplianceIncidentRules(fixture.TenantId, fixture.ProgramId, Uuid.CreateVersion4());
            Assert.Null(incident.Record(new ComplianceIncidentContent(null, null, null, null, "Exact incident source-byte history", "Complete governed incident narrative.",
                "operational", "medium", StartedAt, StartedAt.AddMinutes(10), fixture.ProposerMemberId, false, false,
                Enumerable.Range(0, 1000).Select(index => Uuid.CreateVersion5(incident.Id, "system:" + index)).ToArray(), "confidential",
                Enumerable.Range(0, 1000).Select(index => Uuid.CreateVersion5(incident.Id, "evidence:" + index)).ToArray()),
                fixture.ProposerMemberId, "Recorder", StartedAt.AddMinutes(20)));
            Assert.Null(incident.Assess(1, new ComplianceIncidentImpactAssessmentContent("not_significant", "Reviewed all operating impacts.", true, true, true, true,
                ["scope", "control", "risk", "vendor", "evidence"], [], [], [], false, false, false), fixture.ActorMemberId, "Assessor", StartedAt.AddMinutes(30)));
            Assert.Null(incident.Resolve(2, new VerifiedIncidentResolution("Incident contained and reviewed.", StartedAt.AddMinutes(45), [Uuid.CreateVersion5(incident.Id, "evidence:0")], []),
                fixture.ActorMemberId, "Resolver", StartedAt.AddHours(1)));
            await IncidentSeeds.WriteAsync(fixture.Writer, fixture.Host.Content, incident);
        }
        var root = Path.Combine(Path.GetTempPath(), "bdgrz-type-ii-close-source-" + Guid.NewGuid().ToString("N"));
        try
        {
            var artifacts = new LocalArtifactContentStore(new ArtifactContentStoreOptions(root, new byte[32], ArtifactContentLimits.MaxContentLength), fixture.CloseClock);
            var publisher = new TypeIIPeriodCloseSourcePublication(artifacts, fixture.Host.Content);
            var sources = new PublishingCloseSources(publisher, includeChange || includeIncident ? new TypeIIPeriodCloseHistory(fixture.Events,
                new RestrictedComplianceRecordVisibility(new RecordingPermissionAuthorizer(true)),
                new SignificantChangeReader(fixture.Reader, fixture.Events, fixture.Host.Content, fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()), fixture.Host.Content, new ComplianceIncidentReader(fixture.Reader, fixture.Events, fixture.Host.Content, fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()), fixture.Host.Services.GetRequiredService<INativeEventReceiptReader>()) : null);
            var request = await CloseRequestAsync(fixture);
            var validator = Uuid.CreateVersion4();
            var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", "bdgrz"), new Claim("sub", validator.ToString()),
                new Claim("name", "Independent close validator")], "BdgrzSession"));
            var context = new Cntryl.Portia.RequestContext<RecordTypeIIPeriodCloseValidation>(request,
                new RequestDispatchContext(actor, new HttpInvocation("PUT", "/close-validations", "/close-validations", "close-source-test")));
            var validated = await CloseHandler(fixture, sources).HandleAsync(context, CancellationToken.None);
            Assert.True(validated.IsSuccess, validated.Error?.Message);
            var current = await fixture.Periods.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PeriodId);
            var approved = await fixture.ApproveHandler(RbacPermissions.ManagementExecutiveCiso).HandleAsync(fixture.Context(
                new ApproveTypeIIPeriodClose(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.PeriodId, current.Revision,
                    "Reviewed exact published close source.", [])), CancellationToken.None);
            Assert.True(approved.IsSuccess, approved.Error?.Message);
            current = await fixture.Periods.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PeriodId);
            var frozen = await fixture.FreezeHandler(RbacPermissions.ManagementExecutiveCiso).HandleAsync(fixture.Context(
                new FreezeTypeIIPeriodClose(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.PeriodId, Uuid.CreateVersion4(), current.Revision)), CancellationToken.None);
            Assert.True(frozen.IsSuccess, frozen.Error?.Message);
            current = await fixture.Periods.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PeriodId);
            var snapshot = Assert.Single(current.View!.CloseSnapshots);
            var reference = Assert.Single(snapshot.SourceReferences);
            var manifest = await publisher.ReadAsync(current.View, snapshot.SourceContentManifest!, CancellationToken.None);
            var physical = Assert.Single(manifest.Sources).Content;
            var selected = new AuditPackageSelectionEntry("period", "native_history", reference.SourceType, reference.RecordId,
                reference.Version, physical.FileExtension, reference.ContentSha256, physical.Bytes, "product_calculated", reference.VersionId);
            var input = new AuditPackageContent(fixture.ExaminationId, "type_ii", "type_ii_close_snapshot", snapshot.CloseSnapshotId,
                snapshot.ContentSha256, "Verified period close", [selected], fixture.PeriodId);
            var resolved = await new AuditPackageSourceBuilder(new ExaminationEngagementReader(fixture.Reader, fixture.Events, fixture.Host.Content), fixture.Periods, fixture.Host.Content).ResolveAsync(fixture.TenantId, fixture.ProgramId,
                input, CancellationToken.None);
            Assert.True(resolved.IsSuccess, resolved.Error?.Message);
            var rules = new AuditPackageRules(fixture.TenantId, fixture.ProgramId, Uuid.CreateVersion4());
            Assert.Null(rules.Create(resolved.Value!, fixture.ActorMemberId, "Package recorder", fixture.CloseClock.GetUtcNow()));

            // Act
            var built = await new AuditPackageArchiveBuilder(artifacts).BuildAsync(fixture.TenantId, rules.Current!.Versions[^1].Manifest, CancellationToken.None);
            Assert.True(built.IsSuccess, built.Error?.Message);
            await using var stored = await artifacts.OpenVerifiedAsync(new ArtifactContentReference(fixture.TenantId, built.Value.ArchiveSha256!,
                built.Value.ArchiveBytes!.Value));
            using var zip = new ZipArchive(stored!, ZipArchiveMode.Read);
            var entry = Assert.Single(zip.Entries);
            await using var payload = entry.Open();
            using var bytes = new MemoryStream();
            await payload.CopyToAsync(bytes);
            var sourceBytes = bytes.ToArray();
            var prefix = Encoding.UTF8.GetBytes("bdgrz.snapshot.source.type_ii_close_native_history.v1\0");
            using var body = JsonDocument.Parse(sourceBytes.AsMemory(prefix.Length));

            // Assert
            Assert.Equal(physical.Bytes, sourceBytes.Length);
            Assert.Equal(reference.ContentSha256, Badger.Features.Kernel.Services.ContentDigest.Sha256(sourceBytes));
            Assert.True(sourceBytes.AsSpan(0, prefix.Length).SequenceEqual(prefix));
            Assert.EndsWith(".snapshot", entry.FullName, StringComparison.Ordinal);
            Assert.Equal("application/vnd.bdgrz.canonical-snapshot-source.v1", physical.MediaType);
            Assert.Equal("type_ii_native_history", body.RootElement.GetProperty("family").GetString());
            Assert.Equal(fixture.PeriodEnd.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                body.RootElement.GetProperty("effective_through").GetString());
            Assert.Equal(manifest.RecordedThrough, body.RootElement.GetProperty("recorded_through").GetDateTimeOffset());
            Assert.Equal(request.CommandId, manifest.CloseOperationId);
            Assert.True(body.RootElement.GetProperty("records").GetArrayLength() > 0);
            if (includeIncident)
            {
                var recorded = body.RootElement.GetProperty("records").EnumerateArray().Single(item =>
                    item.GetProperty("payload").TryGetProperty("header", out var header) &&
                    header.TryGetProperty("incident_id", out var incidentId) && incidentId.GetString() == incident!.Id.ToString() &&
                    header.GetProperty("revision").GetInt64() == 1);
                var blob = recorded.GetProperty("content_blobs").EnumerateArray().Single(item =>
                    item.GetProperty("reference").GetProperty("schema").GetString() == ComplianceIncidentContentStore.VersionSchema);
                var exact = Convert.FromBase64String(blob.GetProperty("base64").GetString()!);
                Assert.Equal(blob.GetProperty("reference").GetProperty("bytes").GetInt64(), exact.LongLength);
                Assert.Equal(blob.GetProperty("reference").GetProperty("sha256").GetString(), Badger.Features.Kernel.Services.ContentDigest.Sha256(exact));
                var reconstructed = JsonSerializer.Deserialize(exact, Badger.ComplianceCoreJsonContext.Default.ComplianceIncidentVersionView);
                Assert.Equal("Exact incident source-byte history", reconstructed!.Content.Title);
                Assert.Equal(1000, reconstructed.Content.AffectedSystemIds.Count);
                Assert.Equal(1000, reconstructed.Content.EvidenceArtifactIds.Count);
                Assert.Equal(incident!.Current!.Current!.ContentSha256, reconstructed.ContentSha256);
                Assert.Equal(3, body.RootElement.GetProperty("records").EnumerateArray().Count(item => item.GetProperty("payload").TryGetProperty("header", out var header) &&
                    header.TryGetProperty("incident_id", out var id) && id.GetString() == incident.Id.ToString()));
            }
            if (includeChange)
            {
                var recorded = body.RootElement.GetProperty("records").EnumerateArray().Single(item =>
                    item.GetProperty("payload").TryGetProperty("header", out var header) &&
                    header.TryGetProperty("significant_change_id", out var changeId) && changeId.GetString() == change!.Id.ToString() &&
                    header.GetProperty("revision").GetInt64() == 1);
                var blob = recorded.GetProperty("content_blobs")[0];
                var exact = Convert.FromBase64String(blob.GetProperty("base64").GetString()!);
                Assert.Equal(blob.GetProperty("reference").GetProperty("bytes").GetInt64(), exact.LongLength);
                Assert.Equal(blob.GetProperty("reference").GetProperty("sha256").GetString(), Badger.Features.Kernel.Services.ContentDigest.Sha256(exact));
                var reconstructed = JsonSerializer.Deserialize(exact, Badger.ComplianceCoreJsonContext.Default.SignificantChangeView);
                Assert.Equal("Exact source-byte history", reconstructed!.Current!.Content.Title);
                Assert.Equal(1000, reconstructed.Current.Content.AffectedSystemIds.Count);
                Assert.Equal(change!.Current!.Current!.ContentSha256, reconstructed.Current.ContentSha256);
            }
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    sealed class PublishingCloseSources(TypeIIPeriodCloseSourcePublication publication, TypeIIPeriodCloseHistory? history = null) : ITypeIIPeriodCloseReconciliation
    {
        public async ValueTask<Result<TypeIIPeriodCloseValidationContent>> ReadAsync(TypeIIPeriodReadSnapshot period, ClaimsPrincipal actor,
            Uuid requesterUserId, OperationProvenance operation, CancellationToken ct)
        {
            var current = period.View!;
            var native = period.OccurrenceGenerations.Select(fact => TypeIIPeriodCloseHistory.Capture(period.Stream, fact)).ToList();
            if (history is not null)
            {
                var captured = await history.ReadAsync(current, actor, operation.AcceptedAt, ct);
                Assert.Empty(captured.Blockers);
                native.AddRange(captured.Records);
            }
            var facts = native.ToArray();
            var published = await publication.PublishAsync(current, operation, "type_ii_native_history", facts, [], ct);
            var manifest = await publication.SealAsync(current, operation, [published.Published], ct,
                TypeIBaselineSourceFamilies.Required.Select(family => TypeIBaselineContentIdentity.Coverage(family, [])).ToArray());
            var expected = current.ExpectedOccurrences.Select(item => item.OccurrenceId).ToArray();
            return Result<TypeIIPeriodCloseValidationContent>.Success(new([published.Reference], expected, expected, [], [], [])
            { SourceContentManifest = manifest, RecordedThrough = operation.AcceptedAt });
        }
    }
}
