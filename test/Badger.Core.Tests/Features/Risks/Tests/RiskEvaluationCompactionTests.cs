using System.Reflection;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Risks.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskEvaluationCompactionTests
{
    [Fact]
    public async Task ShouldKeepOwnerAuthorityBoundedGivenLongAssessmentHistory()
    {
        // Arrange
        await using var source = new RiskEvaluationSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var risk = Uuid.CreateVersion4();
        var actor = Uuid.CreateVersion4();
        var method = new RiskMethodRules(tenant, program);
        var now = source.Clock.Now;
        Assert.Null(method.Publish(program, 0, RiskMethodTests.Scale(), RiskMethodTests.Scale(), 12, ActorReference.ForMember(actor, "Lead"), now));
        var rules = new RiskEvaluationRules(tenant, risk);
        for (var index = 0; index < 100; index++)
            Assert.Null(rules.RecordAssessment(program, index, Uuid.CreateVersion4(), method.Current!, "inherent", 2, 2,
                new string('界', 4000), actor, "Assessor", now.AddMinutes(index)));
        await source.SeedAsync(rules);
        var evaluation = await source.Reader.HydrateAsync(new RiskEvaluation(tenant, risk), TestContext.Current.CancellationToken);
        var facts = await source.FactsAsync(tenant, risk);

        // Act
        var collections = typeof(RiskEvaluation).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(field => field.GetValue(evaluation) is System.Collections.ICollection).ToArray();
        var maximum = facts.Max(value => JsonSerializer.SerializeToUtf8Bytes(value, value.GetType(), ComplianceCoreJsonMetadata.Default).Length);
        var read = await source.Evaluations.ReadAsync(tenant, program, risk, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(collections);
        Assert.True(maximum <= 8192, $"A native evaluation fact must remain compact; largest source was {maximum} bytes.");
        Assert.Equal(100, evaluation.Revision);
        Assert.Equal(100, read.ToView().Assessments.Count);
        Assert.All(read.ToView().Assessments, value => Assert.Equal(new string('界', 4000), value.Rationale));
    }
}
