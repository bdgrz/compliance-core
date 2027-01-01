using Badger.Tests.Testing;
using System.Runtime.CompilerServices;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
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
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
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
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Content.Persistence;
using Badger.Features.Examinations.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
using Badger.Features.SystemDescription.Handlers;
namespace Badger.Tests.Features.SystemDescription.Tests;

public sealed partial class SystemDescriptionDraftCommandHandlerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRejectWellHashedSnapshotProofGivenNoncanonicalClaimedOrResolvedSourceStream(bool forgeClaim)
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedBaselineAsync();
        var resolved = await fixture.Sources.ResolveAsync(fixture.TenantId, fixture.ProgramId, fixture.ExaminationId, null, CancellationToken.None);
        Assert.True(resolved.IsSuccess, resolved.Error?.Message);
        var proof = await fixture.PeriodContent.ReadJsonAsync<SystemDescriptionSnapshotSourceProof>(fixture.TenantId.ToString(), resolved.Value.Proof, ct: TestContext.Current.CancellationToken);
        var canonical = proof.Facts[0].Fact.Stream;
        var foreign = new EventStreamAddress(fixture.TenantId.ToString(), "another-owner", canonical.Resource);
        if (forgeClaim)
            proof = proof with { Facts = [proof.Facts[0] with { Fact = proof.Facts[0].Fact with { Stream = foreign } }] };
        var reference = await fixture.PeriodContent.WriteJsonAsync(fixture.TenantId.ToString(), Uuid.CreateVersion4(),
            SystemDescriptionSnapshotSources.Schema, proof, TestContext.Current.CancellationToken);
        var verifier = new SystemDescriptionSnapshotSources(new ForeignStreamReader(fixture.PeriodEvents, canonical, foreign), fixture.PeriodContent);

        // Act
        var failure = await Record.ExceptionAsync(() => verifier.VerifyAsync(fixture.TenantId, fixture.ProgramId, proof.Scope, proof.Sources, reference, CancellationToken.None).AsTask());

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRejectSnapshotProofGivenMissingNativeEventIdentityOrVersion(bool missingEvent)
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedBaselineAsync();
        var resolved = await fixture.Sources.ResolveAsync(fixture.TenantId, fixture.ProgramId, fixture.ExaminationId, null, CancellationToken.None);
        var proof = await fixture.PeriodContent.ReadJsonAsync<SystemDescriptionSnapshotSourceProof>(fixture.TenantId.ToString(),
            resolved.Value.Proof, TestContext.Current.CancellationToken);
        var source = proof.Facts[0];
        proof = proof with { Facts = [source with { Fact = missingEvent ? source.Fact with { EventId = Uuid.Empty } : source.Fact with { AggregateVersion = 0 } }] };
        var reference = await fixture.PeriodContent.WriteJsonAsync(fixture.TenantId.ToString(), Uuid.CreateVersion4(),
            SystemDescriptionSnapshotSources.Schema, proof, TestContext.Current.CancellationToken);
        var verifier = new SystemDescriptionSnapshotSources(fixture.PeriodEvents, fixture.PeriodContent);

        // Act
        var failure = await Record.ExceptionAsync(() => verifier.VerifyAsync(fixture.TenantId, fixture.ProgramId, proof.Scope, proof.Sources, reference, CancellationToken.None).AsTask());

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(failure);
    }

    [Fact]
    public async Task ShouldKeepExactHistoricalSnapshotQualificationGivenLaterExaminationBaselineAmendment()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedBaselineAsync();
        var created = await fixture.CreateHandler().HandleAsync(fixture.Context(new CreateSystemDescriptionDraft(fixture.TenantId, fixture.ProgramId,
            fixture.DescriptionId, fixture.ExaminationId, "Historical narrative", Sections())), CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);
        var source = await fixture.Descriptions.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.DescriptionId, TestContext.Current.CancellationToken);
        var proof = source.Owner.SourceSnapshotContent;
        var engagement = await fixture.Examinations.ReadAsync(fixture.TenantId, fixture.ProgramId,
            fixture.ExaminationId, TestContext.Current.CancellationToken);
        var replacement = new TypeIBaselineSourceReference("approved_boundary", fixture.BoundaryId, Uuid.CreateVersion4(), 3, new string('b', 64));
        var preview = Badger.Tests.Features.Examinations.Tests.TypeIBaselinePreviewTestFactory.Create(fixture.TenantId, fixture.ProgramId,
            fixture.ExaminationId, [replacement]);
        Assert.Null(engagement.Rules.AmendBaseline(engagement.Owner.Revision, Uuid.CreateVersion4(), preview, [fixture.BoundaryId], [], "Updated baseline source",
            fixture.UserMemberId, "Baseline author", Now.AddMinutes(5)));
        await ExaminationSeeds.WriteAsync(fixture.Reader, fixture.Writer, fixture.PeriodEvents, fixture.PeriodContent,
            engagement.Rules, TestContext.Current.CancellationToken);
        var review = new ReviewSystemDescription(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.DescriptionId, 1, "approve", "Reviewed historical exact snapshot", 1);
        var reviewed = await new ReviewSystemDescriptionHandler(fixture.Operations).HandleAsync(FixtureMemberContext(review, fixture.ReviewerId), CancellationToken.None);
        Assert.True(reviewed.IsSuccess, reviewed.Error?.Message);

        // Act
        var approved = await new ApproveSystemDescriptionHandler(fixture.Operations).HandleAsync(FixtureMemberContext(new ApproveSystemDescription(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.DescriptionId, 1, "Approve exact historical snapshot", 2), fixture.ApproverId), CancellationToken.None);
        var current = await fixture.Descriptions.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.DescriptionId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(approved.IsSuccess, approved.Error?.Message);
        Assert.Equal("approved", current.CurrentVersion!.Status);
        Assert.Equal(fixture.BaselineId, current.CurrentVersion.Scope.TypeIBaselineId);
        Assert.Equal(proof, current.Owner.SourceSnapshotContent);
        Assert.Equal(fixture.BaselineSourceVersionId, Assert.Single(current.CurrentVersion.Content.Sources).VersionId);
    }

    static Cntryl.Portia.RequestContext<T> FixtureMemberContext<T>(T request, Uuid user) where T : IRequestBase => new(request,
        new RequestDispatchContext(new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([
            new System.Security.Claims.Claim("iss","bdgrz"),new System.Security.Claims.Claim("sub",user.ToString()),
            new System.Security.Claims.Claim("name","Independent member")], "UnitTest")), new HttpInvocation("PUT", "/description", "/description", "snapshot-proof-test")));
    sealed class ForeignStreamReader(IDomainEventReader inner, EventStreamAddress canonical, EventStreamAddress foreign) : IDomainEventReader
    {
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset, CancellationToken ct) => Rewrite(inner.ReadAsync(canonical, fromOffset, ct), ct);
        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor, CancellationToken ct) => Rewrite(inner.ReadAsync(
            EventStreamPattern.ForPattern(canonical.Realm, canonical.Area, canonical.Resource), cursor, ct), ct);
        async IAsyncEnumerable<DomainEventRecord> Rewrite(IAsyncEnumerable<DomainEventRecord> records, [EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var record in records.WithCancellation(ct))
                yield return record with { Stream = foreign };
        }
    }
}
