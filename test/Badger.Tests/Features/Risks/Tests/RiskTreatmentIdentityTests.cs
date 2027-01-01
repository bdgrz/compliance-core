using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Risks.Rules;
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
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskTreatmentIdentityTests
{
    [Fact]
    public async Task ShouldReplayWithoutRestoringOldTreatmentGivenLaterChoice()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var risk = Uuid.CreateVersion4();
        var command = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var actor = RbacIds.Member(tenant, user);
        var now = DateTimeOffset.UtcNow;
        var method = new RiskMethodRules(tenant, program);
        Assert.Null(method.Publish(program, 0, RiskMethodTestData.Scale(), RiskMethodTestData.Scale(), 12,
            ActorReference.ForMember(actor, "Author"), now));
        var owner = new RiskEvaluationRules(tenant, risk, command);
        Assert.Null(owner.RecordAssessment(program, 0, Uuid.CreateVersion4(), method.Current!, "inherent", 2, 2,
            "Initial assessment", actor, "Assessor", now));
        var request = new ChooseRiskTreatment(command, tenant, program, risk, 1, "accept", "Original choice");
        Assert.Null(owner.ChooseTreatment(request, actor, "Original display", now));
        Assert.Null(owner.ChooseTreatment(program, 2, "mitigate", "Later choice", actor, "Author", now));
        await using var source = new RiskEvaluationSourceFixture();
        await source.SeedAsync(owner);
        var facts = await source.FactsAsync(tenant, risk);
        var hydrated = await source.Evaluations.ReadAsync(tenant, program, risk, TestContext.Current.CancellationToken);

        // Act
        var original = await source.Operations().ChooseTreatmentAsync(RiskEvaluationSourceFixture.Context(request, user), CancellationToken.None);
        var changed = await source.Operations().ChooseTreatmentAsync(RiskEvaluationSourceFixture.Context(request with { ExpectedRevision = 2 }, user), CancellationToken.None);

        // Assert
        Assert.True(original.IsSuccess, original.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal("mitigate", hydrated.Treatment!.Kind);
        Assert.Equal(3, hydrated.Revision);
        Assert.Equal(facts.Count, (await source.FactsAsync(tenant, risk)).Count);
    }

    [Fact]
    public async Task ShouldRejectAnotherCommandKindGivenAlreadyAcceptedEvaluationIdentity()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var risk = Uuid.CreateVersion4();
        var command = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var actor = RbacIds.Member(tenant, user);
        var now = DateTimeOffset.UtcNow;
        var method = new RiskMethodRules(tenant, program);
        Assert.Null(method.Publish(program, 0, RiskMethodTestData.Scale(), RiskMethodTestData.Scale(), 12,
            ActorReference.ForMember(actor, "Author"), now));
        var owner = new RiskEvaluationRules(tenant, risk, command);
        Assert.Null(owner.RecordAssessment(program, 0, command, method.Current!, "inherent", 2, 2,
            "Initial assessment", actor, "Assessor", now));

        await using var source = new RiskEvaluationSourceFixture();
        await source.SeedAsync(owner);

        // Act
        var result = await source.Operations().ChooseTreatmentAsync(RiskEvaluationSourceFixture.Context(new ChooseRiskTreatment(command, tenant, program, risk, 1,
            "accept", "Another command"), user), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(1, owner.Revision);
        Assert.Null(owner.Treatment);
    }
}
