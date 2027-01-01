using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Independence.Services;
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
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskAcceptanceIdentityTests
{
    [Theory]
    [InlineData("rationale")]
    [InlineData("expiry")]
    [InlineData("actor")]
    [InlineData("revision")]
    [InlineData("waiver")]
    public async Task ShouldBindAllOriginalAcceptanceFieldsGivenLaterResidualAssessment(string change)
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var risk = Uuid.CreateVersion4();
        var command = Uuid.CreateVersion4();
        var assessor = Uuid.CreateVersion4();
        var approverUser = Uuid.CreateVersion4();
        var approver = RbacIds.Member(tenant, approverUser);
        var residual = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var expires = now.AddMonths(6);
        var method = new RiskMethodRules(tenant, program);
        Assert.Null(method.Publish(program, 0, RiskMethodTestData.Scale(), RiskMethodTestData.Scale(), 12,
            ActorReference.ForMember(approver, "Author"), now));
        var owner = new RiskEvaluationRules(tenant, risk, command);
        Assert.Null(owner.RecordAssessment(program, 0, Uuid.CreateVersion4(), method.Current!, "inherent", 2, 2,
            "Inherent", assessor, "Assessor", now));
        Assert.Null(owner.ChooseTreatment(program, 1, "accept", "Accept within tolerance", assessor, "Author", now));
        Assert.Null(owner.RecordAssessment(program, 2, residual, method.Current!, "residual", 2, 2,
            "Residual", assessor, "Assessor", now));
        var request = new AcceptRisk(command, tenant, program, risk, 3, residual, "compliance_lead", expires, "Original acceptance");
        Assert.Null(owner.Accept(program, 3, command, residual, method.Current!, "compliance_lead", true,
            expires, request.Rationale, approver, "Original approver", now));
        Assert.Null(owner.RecordAssessment(program, 4, Uuid.CreateVersion4(), method.Current!, "residual", 1, 1,
            "Later residual", assessor, "Assessor", now));
        await using var source = new RiskEvaluationSourceFixture();
        await source.SeedAsync(owner);
        var facts = await source.FactsAsync(tenant, risk);
        var hydrated = await source.Evaluations.ReadAsync(tenant, program, risk, TestContext.Current.CancellationToken);
        var permissions = new PermissionBackedAccessGrantPermissionAuthorizer(new RecordingPermissionAuthorizer(true));
        var governance = new RiskGovernanceReader(source.Reader, source.Events, source.Content);
        var waivers = new SeparationOfDutiesWaiverProofResolver(source.Reader, new EventStoreSourceFactResolver(source.Events));

        // Act
        var original = await source.Operations().AcceptAsync(RiskEvaluationSourceFixture.Context(request, approverUser), permissions, governance, waivers, CancellationToken.None);
        var changed = await source.Operations().AcceptAsync(RiskEvaluationSourceFixture.Context(request with
        {
            Rationale = change == "rationale" ? "Changed acceptance" : request.Rationale,
            ExpiresAt = change == "expiry" ? expires.AddDays(1) : expires,
            ExpectedRevision = change == "revision" ? 4 : request.ExpectedRevision,
            SeparationOfDutiesWaiverId = change == "waiver" ? Uuid.CreateVersion4() : null,
        }, change == "actor" ? Uuid.CreateVersion4() : approverUser), permissions, governance, waivers, CancellationToken.None);
        var result = Assert.IsType<Result<RiskAcceptanceView>>(original);
        var conflict = Assert.IsType<Result<RiskAcceptanceView>>(changed);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(residual, result.Value.ResidualAssessmentId);
        Assert.Equal("Original approver", result.Value.Approver.Display);
        Assert.Equal(RequestErrorKind.Conflict, conflict.Error?.Kind);
        Assert.Equal(5, hydrated.Revision);
        Assert.Equal(facts.Count, (await source.FactsAsync(tenant, risk)).Count);
    }
}
