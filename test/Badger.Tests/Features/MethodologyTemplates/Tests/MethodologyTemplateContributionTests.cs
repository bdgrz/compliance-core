using Badger.Tests.Testing;
using System.Text.Json;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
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
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class MethodologyTemplateContributionTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ContributionId = Uuid.CreateVersion4();
    static readonly Uuid SourceRecordId = Uuid.CreateVersion4();
    static readonly Uuid TemplateId = Uuid.CreateVersion4();
    static readonly Uuid ContributorId = Uuid.CreateVersion4();
    static readonly Uuid ReviewerId = Uuid.CreateVersion4();
    static readonly Uuid AcceptorId = Uuid.CreateVersion4();
    static readonly Uuid TemplateAuthorId = Uuid.CreateVersion4();
    static readonly Uuid TemplateReviewerId = Uuid.CreateVersion4();
    static readonly Uuid TemplateApproverId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 18, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldShareOnlyReviewedDeidentifiedContributionAndRetainNoClientIdentityInTemplateGivenAcceptance()
    {
        // Arrange
        await using var contribution = new MethodologyTemplateContributionScenario(Now);
        var proposedContent = new MethodologyTemplateRecordContent("quarterly-access-review", "control",
            "Review privileged access", "The owner reviews privileged access quarterly.", []);

        // Act
        var proposed = await contribution.ProposeAsync(new ProposeDeidentifiedTemplateContribution(TenantId,
            ContributionId, SourceRecordId, 3, proposedContent,
            "Removed customer name, user references, evidence and engagement identifiers."), ContributorId);
        contribution.Clock.Now = Now.AddMinutes(1);
        var selfReview = await contribution.ReviewAsync(new ReviewTemplateContribution(Uuid.CreateVersion4(),
            TenantId, ContributionId, "approved", "Ready to reuse."), ContributorId);
        contribution.Clock.Now = Now.AddMinutes(2);
        var reviewed = await contribution.ReviewAsync(new ReviewTemplateContribution(Uuid.CreateVersion4(),
            TenantId, ContributionId, "approved", "Verified no client identifiers or evidence."), ReviewerId);
        contribution.Clock.Now = Now.AddMinutes(3);
        var accepted = await contribution.AcceptAsync(new AcceptTemplateContribution(Uuid.CreateVersion4(),
            TenantId, ContributionId, "Approved for platform methodology use."), AcceptorId);
        var share = await contribution.Views.ShareAsync(TenantId, ContributionId, TestContext.Current.CancellationToken);
        await using var template = new MethodologyTemplateScenario(Now);
        Assert.True((await template.CreateAsync(new CreateMethodologyTemplate(TemplateId,
            MethodologyTemplateTestData.Content("Platform authored procedure."), "Initial version."), TemplateAuthorId)).IsSuccess);
        var initial = await template.Views.ReadAsync(TemplateId, TestContext.Current.CancellationToken);
        var content = initial!.Versions[^1].Content with
        {
            Records = [.. initial.Versions[^1].Content.Records, share!.Content],
        };
        template.Clock.Now = Now.AddMinutes(4);
        var request = new ReviseMethodologyTemplateDraft(Uuid.CreateVersion4(), TemplateId, initial.Revision,
            content, "Added a reviewed deidentified access-review procedure.");
        // Exercise the native local boundary with already verified fixture share material. The public cross-tenant
        // transfer producer remains explicitly blocked until its selected exact proof contract is supplied.
        var revised = await template.Operations().ExecuteAsync(MethodologyTemplateScenario.Context(request,
            TemplateAuthorId), TemplateId, request.CommandId, nameof(ReviseMethodologyTemplateDraft),
            request.ExpectedRevision, (owner, member) => owner.PrepareRevise(request.ExpectedRevision),
            (rules, member, display, at) => rules.ReviseDraftWithAcceptedContribution(request.ExpectedRevision,
                request.Content, share!, request.ChangeNotes, member, display, at), CancellationToken.None);
        var current = await template.Views.ReadAsync(TemplateId, TestContext.Current.CancellationToken);
        var contributionEvents = await contribution.FactsAsync(TenantId);
        var contributionReplay = new AggregateScenario<MethodologyTemplateContribution>(
            new MethodologyTemplateContribution(TenantId, ContributionId)).Given(contributionEvents.ToArray()).Aggregate;
        var contributionView = await contribution.Views.ReadAsync(TenantId, ContributionId, TestContext.Current.CancellationToken);
        var events = await template.FactsAsync(TemplateId);
        var templateReplay = new AggregateScenario<MethodologyTemplate>(new MethodologyTemplate(TemplateId))
            .Given(events.ToArray()).Aggregate;
        var replayView = await template.Views.ReadAsync(templateReplay, CancellationToken.None);

        // Assert
        Assert.True(proposed.IsSuccess, proposed.Error?.Message);
        Assert.Equal(RequestErrorKind.Forbidden, selfReview.Error?.Kind);
        Assert.True(reviewed.IsSuccess, reviewed.Error?.Message);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        Assert.True(revised.IsSuccess, revised.Error?.Message);
        Assert.NotNull(share);
        Assert.Equal("accepted", contributionView!.Status);
        Assert.DoesNotContain(TenantId.ToString(), JsonSerializer.Serialize(share));
        Assert.DoesNotContain(SourceRecordId.ToString(), JsonSerializer.Serialize(share));
        Assert.DoesNotContain(TenantId.ToString(), JsonSerializer.Serialize(events));
        Assert.DoesNotContain(SourceRecordId.ToString(), JsonSerializer.Serialize(events));
        Assert.Equal("accepted", contributionReplay.Status);
        Assert.Equal(SourceRecordId, contributionView.SourceRecordId);
        Assert.Equal(current!.ContentSha256, replayView!.ContentSha256);
        Assert.Equal(share.AcceptanceId, current!.Versions[^1].AcceptedContributions!.Single().AcceptanceId);
        Assert.Equal(share.ContentSha256, current.Versions[^1].AcceptedContributions!.Single().ContentSha256);
        Assert.Equal("quarterly-access-review", current.Versions[^1].Content.Records[^1].EntryKey);
    }

    [Fact]
    public async Task ShouldRejectSourceIdentifiersAndUnreviewedAcceptanceGivenDeidentifiedContribution()
    {
        // Arrange
        await using var contribution = new MethodologyTemplateContributionScenario(Now);
        var sourceIdentifier = new MethodologyTemplateRecordContent("unsafe", "policy", "Client-specific policy",
            $"Evidence for {TenantId} was kept in {SourceRecordId}.", []);
        var rejected = await contribution.ProposeAsync(new ProposeDeidentifiedTemplateContribution(TenantId,
            ContributionId, SourceRecordId, 1, sourceIdentifier, "No client identifiers were included."), ContributorId);
        var safe = await contribution.ProposeAsync(new ProposeDeidentifiedTemplateContribution(TenantId,
            ContributionId, SourceRecordId, 1, new MethodologyTemplateRecordContent("safe", "policy", "Review policy",
                "The owner reviews the policy annually.", []), "Removed identifying details."), ContributorId);

        // Act
        contribution.Clock.Now = Now.AddMinutes(1);
        var prematureAcceptance = await contribution.AcceptAsync(new AcceptTemplateContribution(Uuid.CreateVersion4(),
            TenantId, ContributionId, "No review has occurred."), AcceptorId);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, rejected.Error?.Kind);
        Assert.True(safe.IsSuccess, safe.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, prematureAcceptance.Error?.Kind);
        Assert.Null(await contribution.Views.ShareAsync(TenantId, ContributionId, TestContext.Current.CancellationToken));
    }
}
