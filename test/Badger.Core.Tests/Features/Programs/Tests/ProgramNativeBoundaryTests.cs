using System.Reflection;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Handlers;
using Badger.Features.Programs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Programs.Tests;

public sealed class ProgramNativeBoundaryTests
{
    [Fact]
    public async Task ShouldKeepCurrentCriteriaAuthorityGivenManyEditionSelections()
    {
        // Arrange
        await using var fixture = new ProgramNativeFixture();
        var rules = new ProgramRules(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var member = Uuid.CreateVersion4();
        var at = new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);
        Assert.Null(rules.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null), member, "Manager", at));
        var first = Uuid.CreateVersion4();
        var current = first;
        for (var index = 0; index < 32; index++)
        {
            current = index == 0 ? first : Uuid.CreateVersion4();
            Assert.Null(rules.SelectCriteriaEdition(index + 1, current, member, "Manager", at.AddMinutes(index + 1)));
        }

        await fixture.PublishAsync(rules);
        var history = await fixture.Programs.HistoryAsync(rules.TenantId, rules.Id, TestContext.Current.CancellationToken);
        var owner = history.Owner;

        // Act
        var retained = typeof(ComplianceProgram).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(owner) is global::System.Collections.ICollection { Count: > 1 }).ToArray();

        // Assert
        Assert.Empty(retained);
        Assert.Equal(33, owner.Revision);
        Assert.Equal(current, owner.CriteriaEditionId);
        Assert.Equal(first, history.CriteriaSelectionAt(at.AddMinutes(1))?.EditionId);
    }

    [Fact]
    public async Task ShouldReturnSelectedCreationIdentityGivenSameProgramCommandDispatchedTwice()
    {
        // Arrange
        await using var provider = ProgramManagementServices.Build(new RecordingPermissionAuthorizer(allowed: true),
            portia => portia.AddRequestHandler<CreateProgramHandler>(), services =>
            {
                services.AddSingleton<ICriteriaPublicationAuthority>(new ProgramSeeds.FixturePublicationAuthority());
                services.AddSingleton<IAccessAdmissionAuthority>(new ProgramSeeds.FixtureAdmissionAuthority(TimeProvider.System));
            });
        await using var scope = provider.CreateAsyncScope();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var actor = ProgramManagementServices.Actor(Uuid.CreateVersion4());
        // The selected creation identity is required authored input; unrelated dispatch traces do not allocate another program.
        var json = """{"program_id":"__program__","tenant_id":"__tenant__","name":"SOC 2","plan":{"target_readiness_date":null,"target_type_i_as_of_date":null,"target_type_ii_start_date":null,"target_type_ii_end_date":null,"readiness_advisor":null,"audit_firm":null},"edition_id":"__edition__"}"""
            .Replace("__program__", program.ToString(), StringComparison.Ordinal)
            .Replace("__tenant__", tenant.ToString(), StringComparison.Ordinal)
            .Replace("__edition__", Uuid.CreateVersion4().ToString(), StringComparison.Ordinal);
        var request = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.CreateProgram)!;
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var first = await bus.SendAsync(request, actor, TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess, first.Error?.Message);

        // Act
        var replay = await bus.SendAsync(request, actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(first.Value, replay.Value);
        Assert.Equal(program, replay.Value.ProgramId);
    }
}
