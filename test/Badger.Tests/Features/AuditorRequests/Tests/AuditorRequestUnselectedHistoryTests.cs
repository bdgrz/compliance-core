using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.AuditorRequests.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditorRequests.Tests;

public sealed class AuditorRequestUnselectedHistoryTests
{
    [Fact]
    public async Task ShouldRejectDuplicateUnselectedCommentGivenDefaultRequestHydration()
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var record = await SeedDuplicateAsync(fixture);

        // Act
        var error = await Record.ExceptionAsync(async () => _ = await fixture.Reader.HydrateAsync(
            new AuditorRequest(fixture.TenantId, fixture.ProgramId, record.RequestId, record.RequestId), TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(error);
        Assert.IsNotType<ImmutableContentUnavailableException>(error);
    }

    [Fact]
    public async Task ShouldRejectExactEarlierRecordRetryGivenDuplicatedUnselectedComment()
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var record = await SeedDuplicateAsync(fixture);
        Result result = default;

        // Act
        var error = await Record.ExceptionAsync(async () => result = await fixture.Handler<RecordAuditorRequestHandler>()
            .HandleAsync(fixture.Context(record), CancellationToken.None));

        // Assert
        Assert.False(error is null && result.IsSuccess,
            "An earlier accepted root must not bypass whole-prefix duplicate admission validation.");
        if (error is not null)
            Assert.IsType<ImmutableContentIntegrityException>(error);
        else
        {
            Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
            Assert.False(result.Error!.IsTransient);
        }
    }

    static async Task<RecordAuditorRequest> SeedDuplicateAsync(AuditorRequestFixture fixture)
    {
        await fixture.SeedMemberAsync(fixture.UserId);
        var record = fixture.NewRecordCommand();
        var recorded = await fixture.Handler<RecordAuditorRequestHandler>().HandleAsync(fixture.Context(record),
            CancellationToken.None);
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        var comment = new RecordAuditorRequestComment(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            record.RequestId, "A fully frozen comment admission.", "internal", 1);
        var first = await fixture.Handler<RecordAuditorRequestCommentHandler>().HandleAsync(fixture.Context(comment),
            CancellationToken.None);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var owner = await fixture.RequestAsync(record.RequestId);
        AuditorCommentAdmitted? prior = null;
        await foreach (var item in fixture.Events.ReadAsync(owner.Stream, 0, CancellationToken.None))
            if (item.Event is AuditorCommentAdmitted admitted)
                prior = admitted;
        Assert.NotNull(prior);
        var duplicateCommand = comment with { ExpectedRequestRevision = owner.Revision };
        var operation = prior.Operation with
        {
            OriginalExpectedRevision = (ulong)owner.Revision,
            AuthoredIntentSha256 = AuditorCommands.Digest(duplicateCommand),
        };
        var original = await fixture.ReadAsync<ChildAdmissionIntent>(prior.Intent);
        var authored = await AuditorContent.WriteAsync(fixture.Content, fixture.TenantId, AuditorContent.CommentSchema,
            new AuditorCommentContent(fixture.ProgramId, record.RequestId, comment.CommentId, comment.Body,
                comment.Compartment, fixture.MemberId, operation.Actor.Display, operation.AcceptedAt), CancellationToken.None);
        var intent = await AuditorContent.WriteAsync(fixture.Content, fixture.TenantId, ChildAdmissionIntent.Schema,
            new ChildAdmissionIntent(AuditorContent.Header(operation, operation.AcceptedAt), record.RequestId,
                (ulong)owner.Generation, AdmittedChildKind.AuditorComment, comment.CommentId, authored,
                original.SelectedSourceProofs, (ulong)owner.Revision + 1), CancellationToken.None);
        var response = await AuditorContent.AcceptedResponseAsync(fixture.Content, fixture.TenantId, comment.CommentId,
            operation.AcceptedAt, CancellationToken.None);
        var frozen = await FirstResponses.FreezeAsync(fixture.Content, fixture.TenantId.ToString(), response,
            CancellationToken.None);
        var duplicate = new AuditorCommentAdmitted(owner.Stream, owner.Revision + 1, owner.Generation, intent, null,
            operation, frozen, null);
        duplicate.AttachMetadata(prior.Metadata with { EventId = Uuid.CreateVersion4(), AggregateVersion = owner.Version + 1 });
        await fixture.Events.AppendAsync(owner.Stream, owner.CommittedStreamPosition, [duplicate], CancellationToken.None);
        return record;
    }
}
