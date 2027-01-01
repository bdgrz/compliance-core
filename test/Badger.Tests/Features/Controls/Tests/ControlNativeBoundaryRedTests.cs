using System.Text.Json;
using Badger;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Events;
using Badger.Features.Controls.Handlers;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Controls.Tests;

public sealed class ControlNativeBoundaryRedTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldCreateBusinessValidLargeControlGivenImmutableContentBoundary()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var content = Content("Large") with
        {
            Description = new string('d', 8000),
            ImplementationNarrative = new string('n', 12000),
            ExpectedEvidenceDescriptions = Enumerable.Range(0, 20).Select(_ => new string('e', 1990)).ToArray(),
        };
        Assert.True(JsonSerializer.SerializeToUtf8Bytes(content).Length > 48 * 1024);
        var user = Uuid.CreateVersion4();
        var id = ControlDraft.IdFor(tenant, program, "AC-LARGE");
        await using var source = new ControlSourceFixture();
        await source.SeedProgramAsync(tenant, program, user);
        var handler = new CreateControlDraftHandler(source.Operations(), source.Reader, new ValidApplicability());

        // Act
        var result = await handler.HandleAsync(ControlSourceFixture.Context(
            new CreateControlDraft(tenant, program, "AC-LARGE", content), user), CancellationToken.None);
        var facts = await source.FactsAsync(tenant, id);
        var view = await source.Controls.ReadAsync(tenant, program, id, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(JsonSerializer.Serialize(content with { Applicability = [] }), JsonSerializer.Serialize(view.CurrentContent));
        var fact = Assert.IsType<ControlDraftCreated>(Assert.Single(facts));
        Assert.Equal(ControlFactContent.DraftSchema, fact.Content.Schema);
        Assert.True(JsonSerializer.SerializeToUtf8Bytes(fact,
            ComplianceCoreJsonContext.Default.ControlDraftCreated).Length < 8 * 1024);
        var recovered = await source.Content.ReadJsonAsync<ControlDraftContent>(tenant.ToString(), fact.Content, ct: TestContext.Current.CancellationToken);
        Assert.Equal(JsonSerializer.Serialize(content with { Applicability = [] }), JsonSerializer.Serialize(recovered));
    }

    [Fact]
    public async Task ShouldReplayOriginalRevisionGivenLaterControlContentAndStableLogicalRequest()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var id = ControlDraft.IdFor(tenant, program, "AC-REPLAY-NATIVE");
        await using var provider = ProgramManagementServices.Build(new RecordingPermissionAuthorizer(true),
            portia => portia.AddRequestHandler<CreateControlDraftHandler>().AddRequestHandler<ReviseControlDraftHandler>(),
            services => services.AddSingleton<IControlApplicabilityReferenceValidator>(new ValidApplicability()));
        await ProgramManagementServices.SeedAsync(provider, new ProgramRules(tenant, program), owner =>
        {
            Assert.Null(owner.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null),
                RbacIds.Member(tenant, user), "Lead", Now));
            return Result.Success;
        });
        await RequestScenario.For(provider).GivenActor(ProgramManagementServices.Actor(user))
            .GivenMetadata(new RequestMetadata(id, Uuid.CreateVersion4(), null))
            .When(new CreateControlDraft(tenant, program, "AC-REPLAY-NATIVE", Content("Initial")), TestContext.Current.CancellationToken).ExpectSuccess(new ControlRegistration(id, "AC-REPLAY-NATIVE", 1));
        var logical = Uuid.CreateVersion4();
        var revision = new ReviseControlDraft(logical, tenant, program, id, 1, Content("Second"));
        await RequestScenario.For(provider).GivenActor(ProgramManagementServices.Actor(user))
            .GivenMetadata(new RequestMetadata(logical, Uuid.CreateVersion4(), null))
            .When(revision, TestContext.Current.CancellationToken).ExpectSuccess();
        await RequestScenario.For(provider).GivenActor(ProgramManagementServices.Actor(user))
            .When(new ReviseControlDraft(Uuid.CreateVersion4(), tenant, program, id, 2, Content("Third")),
                TestContext.Current.CancellationToken).ExpectSuccess();

        // Act
        await RequestScenario.For(provider).GivenActor(ProgramManagementServices.Actor(user))
            .GivenMetadata(new RequestMetadata(logical, Uuid.CreateVersion4(), null))
            .When(revision, TestContext.Current.CancellationToken)
            // Assert
            .ExpectSuccess();
    }

    static ControlDraftContent Content(string title) => new(title, "Review access", "Management reviews access",
        "The security lead reviews access quarterly", ["Dated review record"]);

    sealed class ValidApplicability : IControlApplicabilityReferenceValidator
    {
        public ValueTask<Result> ValidateAsync(Uuid tenantId, ControlDraftContent? content, CancellationToken ct = default) =>
            ValueTask.FromResult(Result.Success);
    }
}
