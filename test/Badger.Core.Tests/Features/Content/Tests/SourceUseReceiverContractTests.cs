using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Commands;
using Badger.Features.Remediation.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Content.Tests;

public sealed class SourceUseReceiverContractTests
{
    [Theory]
    [InlineData("access_authorize")]
    [InlineData("access_settle")]
    [InlineData("policy_authorize")]
    [InlineData("policy_settle")]
    [InlineData("provider_authorize")]
    [InlineData("provider_settle")]
    [InlineData("finding_authorize")]
    public void ShouldBindAuthorityFieldsGivenSelectedWireContract(string kind)
    {
        // Arrange
        var command = Uuid.CreateVersion4();
        var root = Uuid.CreateVersion4();
        var owner = Uuid.CreateVersion4();
        var stream = new EventStreamAddress("tenant", "owner", owner.ToString());
        var source = new NativeFactReference(stream, Uuid.CreateVersion4(), 1);
        var intent = new ImmutableContentRef(Uuid.CreateVersion4(), new string('a', 64), 1,
            "application/json", "intent.v1");
        object request = kind switch
        {
            "access_authorize" => new AuthorizeAccessReviewItemCampaignCompletionUse(command, source, stream,
                root, 1, null, intent, owner, source.EventId, 17, root),
            "access_settle" => new SettleAccessReviewItemCampaignCompletionUse(command, source, stream,
                root, 1, null, intent, owner, root, SourceUseSettlementDisposition.Canceled),
            "policy_authorize" => new AuthorizePolicyCampaignParticipantCampaignClosureUse(command, source, stream,
                root, 1, null, intent, owner, source.EventId, 17, root, owner),
            "policy_settle" => new SettlePolicyCampaignParticipantCampaignClosureUse(command, source, stream,
                root, 1, null, intent, owner, root, owner, SourceUseSettlementDisposition.Canceled),
            "provider_authorize" => new AuthorizeProviderAssuranceReportProviderReviewUse(command, source, stream,
                root, 1, null, intent, owner, source.EventId, 17, owner, root),
            "provider_settle" => new SettleProviderAssuranceReportProviderReviewUse(command, source, stream,
                root, 1, null, intent, owner, owner, root, SourceUseSettlementDisposition.Canceled),
            "finding_authorize" => new AuthorizeCorrectiveActionFindingClosureUse(command, source, stream,
                root, 1, null, intent, owner, source.EventId, 17, root, owner),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        var type = ComplianceCoreJsonMetadata.Default.GetTypeInfo(request.GetType())!;
        var wire = JsonSerializer.SerializeToNode(request, type)!;
        var receiving = Uuid.CreateVersion4();
        wire["receiving_owner_id"] = receiving.ToString();
        wire["source_revision"] = 23;

        // Act
        var decoded = wire.Deserialize(type)!;
        var actualReceiving = decoded switch
        {
            AuthorizeAccessReviewItemCampaignCompletionUse value => value.CampaignId,
            SettleAccessReviewItemCampaignCompletionUse value => value.CampaignId,
            AuthorizePolicyCampaignParticipantCampaignClosureUse value => value.CampaignId,
            SettlePolicyCampaignParticipantCampaignClosureUse value => value.CampaignId,
            AuthorizeProviderAssuranceReportProviderReviewUse value => value.ReviewId,
            SettleProviderAssuranceReportProviderReviewUse value => value.ReviewId,
            AuthorizeCorrectiveActionFindingClosureUse value => value.ReceivingOwnerId,
            _ => throw new InvalidOperationException(),
        };

        // Assert
        Assert.Equal(receiving, actualReceiving);
        if (decoded is ISourceUseAuthorization authorization)
            Assert.Equal(23UL, authorization.ExpectedContentRevision);
    }
}
