using System.Security.Claims;
using System.Text.Json;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Handlers;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Models;
using Badger.Features.Work.Authorizers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
namespace Badger.Tests.Features.Programs.Tests;

public sealed class ComplianceProgramTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid MemberId = Uuid.CreateVersion4();
    static readonly Uuid EditionId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 9, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldReturnDomainFailureGivenProgramCreateAndRevisionPrecedence()
    {
        // Arrange
        var program = new ProgramRules(TenantId, ProgramId);
        var valid = new ProgramPlan(null, null, null, null, null, null);
        var invalid = valid with
        {
            TargetTypeIIStartDate = new DateOnly(2028, 4, 1),
            TargetTypeIIEndDate = new DateOnly(2028, 3, 1),
        };

        // Act
        var missing = program.Revise(1, "", invalid, MemberId, "Lead", Now);
        var invalidCreate = program.Create("", invalid, MemberId, "Lead", Now);
        var created = program.Create("SOC 2", valid, MemberId, "Lead", Now);
        var replay = program.Create(" SOC 2 ", valid, MemberId, "Lead", Now);
        var changedCreate = program.Create("", invalid, MemberId, "Lead", Now);
        var stale = program.Revise(0, "", invalid, MemberId, "Lead", Now);
        var invalidCurrent = program.Revise(1, "SOC 2", invalid, MemberId, "Lead", Now);

        // Assert
        Assert.Equal(CommandFailureCode.MissingRecord,
            Assert.IsType<CommandFailure>(missing).Code);
        Assert.Equal("A program requires a name.",
            Assert.IsType<CommandFailure>(invalidCreate).Message);
        Assert.Null(created);
        Assert.Null(replay);
        var alreadyExists = Assert.IsType<CommandFailure>(changedCreate);
        Assert.Equal(CommandFailureCode.StateConflict, alreadyExists.Code);
        Assert.Equal("The program already exists with different content.", alreadyExists.Message);
        var version = Assert.IsType<CommandFailure>(stale);
        Assert.Equal(CommandFailureCode.VersionConflict, version.Code);
        Assert.Equal(1, version.Version?.CurrentRevision);
        Assert.Equal(CommandFailureCode.InvalidContent,
            Assert.IsType<CommandFailure>(invalidCurrent).Code);
        Assert.Single(program.AppliedChanges);
    }

    [Fact]
    public async Task ShouldAttributeProgramToSessionGivenProviderClaimsAppearFirst()
    {
        // Arrange
        await using var provider = Services();
        var userId = Uuid.CreateVersion4();
        var requestId = Uuid.CreateVersion4();
        var actor = new ClaimsPrincipal(new[]
        {
            new ClaimsIdentity(new[]
            {
                new Claim("iss", "https://issuer.example/"),
                new Claim("sub", "external-subject"),
                new Claim("email", "provider@example.com"),
            }, "oidc"),
            new ClaimsIdentity(new[]
            {
                new Claim("iss", "bdgrz"),
                new Claim("sub", userId.ToString()),
                new Claim("email", "session@example.com"),
            }, "BdgrzSession"),
        });

        // Act
        await Create(provider, actor, requestId, "SOC 2")
            .ExpectSuccess(new ProgramRegistration(requestId));
        var events = await ProgramEvents(provider, requestId);

        // Assert
        var created = Assert.IsType<ProgramCreated>(Assert.Single(events));
        Assert.Equal(RbacIds.Member(TenantId, userId), created.ActorMemberId);
        Assert.Equal("session@example.com", created.ActorDisplay);
    }

    [Fact]
    public async Task ShouldReturnOriginalRegistrationGivenIdenticalCreateRetry()
    {
        // Arrange
        await using var provider = Services();
        var requestId = Uuid.CreateVersion4();
        var actor = ProgramManagementServices.Actor(Uuid.CreateVersion4());
        var registration = new ProgramRegistration(requestId);

        // Act
        await Create(provider, actor, requestId, "SOC 2").ExpectSuccess(registration);
        await Create(provider, actor, requestId, " SOC 2 ").ExpectSuccess(registration);
        await Create(provider, actor, requestId, "Different")
            .ExpectFailure(RequestErrorKind.Conflict);
        var events = await ProgramEvents(provider, requestId);

        // Assert
        Assert.IsType<ProgramCreated>(Assert.Single(events));
    }

    [Fact]
    public void ShouldUseSessionSubjectGivenUntrustedEmailAndNoSessionEmail()
    {
        // Arrange
        var userId = Uuid.CreateVersion4();
        var actor = new ClaimsPrincipal(new[]
        {
            new ClaimsIdentity(new[] { new Claim("iss", "bdgrz"),
                new Claim("email", "unauthenticated@example.com") }),
            new ClaimsIdentity(new[] { new Claim("iss", "https://issuer.example/"),
                new Claim("email", "provider@example.com") }, "oidc"),
            new ClaimsIdentity(new[] { new Claim("iss", "bdgrz"),
                new Claim("sub", userId.ToString()) }, "BdgrzSession"),
        });

        // Act
        var found = UserIdentityClaims.TryGetBdgrzSubject(actor, out var subject);
        var display = UserIdentityClaims.BdgrzDisplay(actor, subject);

        // Assert
        Assert.True(found);
        Assert.Equal(userId, subject);
        Assert.Equal(userId.ToString(), display);
    }

    [Fact]
    public async Task ShouldPreserveEventsAndActorSnapshotGivenProgramRevision()
    {
        // Arrange
        var program = new ProgramRules(TenantId, ProgramId);
        var original = new ProgramPlan(null, new DateOnly(2027, 3, 1),
            new DateOnly(2027, 4, 1), new DateOnly(2028, 3, 31), "Advisor A", null);
        var revised = original with { ReadinessAdvisor = "Advisor B" };

        var created = program.Create("SOC 2", original, MemberId, "Lead A", Now);
        var changed = program.Revise(1, "SOC 2 program", revised, MemberId, "Lead B", Now.AddDays(1));

        // Act
        await using var native = new ProgramNativeFixture();
        var events = await ProgramSeeds.FactsAsync(native.Content, program);

        // Assert
        Assert.Null(created);
        Assert.Null(changed);
        Assert.Collection(events,
            ev => Assert.Equal("Lead A", Assert.IsType<ProgramCreated>(ev).ActorDisplay),
            ev =>
            {
                Assert.Equal("ProgramRevised", ev.GetType().Name);
                Assert.Equal(2L, ev.GetType().GetProperty("Revision")?.GetValue(ev));
                Assert.Equal("Lead B", ev.GetType().GetProperty("ActorDisplay")?.GetValue(ev));
            });
    }

    [Fact]
    public void ShouldReturnExactCriteriaSelectionEffectiveAtGivenTime()
    {
        // Arrange
        var program = new ProgramRules(TenantId, ProgramId);
        var plan = new ProgramPlan(null, null, null, null, null, null);
        var firstEdition = Uuid.CreateVersion4();
        var laterEdition = Uuid.CreateVersion4();
        var firstSelectedAt = Now.AddDays(1);
        Assert.Null(program.Create("SOC 2", plan, MemberId, "Lead", Now));
        Assert.Null(program.SelectCriteriaEdition(1, firstEdition, MemberId, "Lead",
            firstSelectedAt));
        Assert.Null(program.SelectCriteriaEdition(2, laterEdition, MemberId, "Lead",
            Now.AddDays(5)));

        // Act
        var selection = program.CriteriaSelectionAt(Now.AddDays(3));

        // Assert
        Assert.Equal(new ProgramCriteriaEditionSelection(2, firstEdition, firstSelectedAt),
            selection);
        Assert.Equal(firstEdition, program.CriteriaEditionAt(Now.AddDays(3)));
    }

    [Fact]
    public async Task ShouldPreserveLegacyActorGivenDifferentReviserAndReplay()
    {
        // Arrange
        var originalMemberId = Uuid.CreateVersion4();
        var replacementMemberId = Uuid.CreateVersion4();
        var program = new ProgramRules(TenantId, ProgramId);
        var plan = new ProgramPlan(null, null, null, null, null, null);
        Assert.Null(program.Create("SOC 2", plan, originalMemberId, "Original name", Now));
        Assert.Null(program.Revise(1, "SOC 2 revised", plan, replacementMemberId,
            "Replacement name", Now.AddDays(1)));
        await using var native = new ProgramNativeFixture();
        var events = await ProgramSeeds.FactsAsync(native.Content, program);
        var original = Assert.IsType<ProgramCreated>(events[0]);
        var replacement = Assert.IsType<ProgramRevised>(events[1]);
        var legacyJson = JsonSerializer.Serialize(original, ComplianceCoreJsonContext.Default.ProgramCreated);
        var legacyRevisionJson = $$"""
            {"program_id":"{{ProgramId}}","revision":1,"name":"SOC 2",
             "plan":{},"actor_member_id":"{{originalMemberId}}",
             "actor_display":"Original name","changed_at":"{{Now:O}}"}
            """;

        // Act
        var replayed = JsonSerializer.Deserialize(legacyJson,
            ComplianceCoreJsonContext.Default.ProgramCreated);
        var projected = JsonSerializer.Deserialize(legacyRevisionJson,
            ComplianceCoreJsonContext.Default.ProgramRevisionView);
        var currentJson = JsonSerializer.Serialize(original,
            ComplianceCoreJsonContext.Default.ProgramCreated);
        using var currentDocument = JsonDocument.Parse(currentJson);

        // Assert
        Assert.Equal(ActorReference.ForMember(originalMemberId, "Original name"), original.Actor);
        Assert.Equal(original.Actor, original.Operation.Actor);
        Assert.Equal(ActorReference.ForMember(originalMemberId, "Original name"), replayed?.Actor);
        Assert.Equal(original.Operation, replayed?.Operation);
        Assert.Equal(ActorReference.ForMember(originalMemberId, "Original name"), projected?.Actor);
        Assert.Equal(ActorReference.ForMember(replacementMemberId, "Replacement name"),
            replacement.Actor);
        Assert.Equal(replacement.Actor, replacement.Operation.Actor);
        Assert.NotEqual(replacement.Actor.Id, replayed?.Actor.Id);
        Assert.Equal("Original name", currentDocument.RootElement.GetProperty("operation").GetProperty("actor")
            .GetProperty("display").GetString());
    }

    [Fact]
    public void ShouldRejectChangedCreateGivenExistingProgramAndPreserveReplay()
    {
        // Arrange
        var program = new ProgramRules(TenantId, ProgramId);
        var original = new ProgramPlan(null, null, null, null, "Advisor A", null);
        Assert.Null(program.Create("SOC 2", original, MemberId, "Lead", Now));
        Assert.Null(program.Revise(1, "SOC 2 revised", original with { ReadinessAdvisor = "Advisor B" },
            MemberId, "Lead", Now.AddMinutes(1)));

        // Act
        var replay = program.Create(" SOC 2 ", original, MemberId, "Lead", Now.AddMinutes(2));
        var changed = program.Create("Different", original, MemberId, "Lead", Now.AddMinutes(2));

        // Assert
        Assert.Null(replay);
        var conflict = Assert.IsType<CommandFailure>(changed);
        Assert.Equal(CommandFailureCode.StateConflict, conflict.Code);
        Assert.Equal("The program already exists with different content.", conflict.Message);
        Assert.Equal(2, program.AppliedChanges.Count);
    }

    [Fact]
    public void ShouldAvoidEventsGivenStaleRevisionOrInvalidPeriod()
    {
        // Arrange
        var program = new ProgramRules(TenantId, ProgramId);

        // Act
        var valid = new ProgramPlan(null, null, null, null, null, null);

        // Assert
        Assert.Null(program.Create("SOC 2", valid, MemberId, "Lead", Now));
        var invalid = valid with
        {
            TargetTypeIIStartDate = new DateOnly(2028, 4, 1),
            TargetTypeIIEndDate = new DateOnly(2028, 3, 1),
        };
        var reversedJourney = valid with
        {
            TargetReadinessDate = new DateOnly(2028, 4, 1),
            TargetTypeIAsOfDate = new DateOnly(2028, 3, 1),
        };

        var stale = program.Revise(0, "Stale", valid, MemberId, "Lead", Now);
        var reversed = program.Revise(1, "Invalid", invalid, MemberId, "Lead", Now);
        var reversedStages = program.Revise(1, "Invalid", reversedJourney, MemberId, "Lead", Now);

        Assert.Equal(CommandFailureCode.VersionConflict,
            Assert.IsType<CommandFailure>(stale).Code);
        Assert.Equal(1, stale.Version?.CurrentRevision);
        Assert.Equal(CommandFailureCode.InvalidContent,
            Assert.IsType<CommandFailure>(reversed).Code);
        Assert.Equal(CommandFailureCode.InvalidContent,
            Assert.IsType<CommandFailure>(reversedStages).Code);
        Assert.Single(program.AppliedChanges);
    }

    static ServiceProvider Services() => ProgramManagementServices.Build(
        new RecordingPermissionAuthorizer(allowed: true),
        portia => portia.AddRequestHandler<CreateProgramHandler>(), services =>
        {
            services.AddSingleton<ICriteriaPublicationAuthority>(new ProgramSeeds.FixturePublicationAuthority());
            services.AddSingleton<IAccessAdmissionAuthority>(new ProgramSeeds.FixtureAdmissionAuthority(TimeProvider.System));
        });

    static RequestExpectations<ProgramRegistration> Create(IServiceProvider provider,
        ClaimsPrincipal actor, Uuid requestId, string name) => RequestScenario.For(provider)
        .GivenActor(actor)
        .GivenMetadata(new RequestMetadata(requestId, requestId, null))
        .When(new CreateProgram(requestId, TenantId, name,
            new ProgramPlan(null, null, null, null, null, null), EditionId))
        .ExpectAuthorized()
        .ExpectHandled();

    static async Task<List<DomainEvent>> ProgramEvents(IServiceProvider provider, Uuid programId)
    {
        var events = new List<DomainEvent>();
        await foreach (var record in provider.GetRequiredService<IEventStore>().ReadAsync(
                           new ComplianceProgram(TenantId, programId).Stream, 0,
                           CancellationToken.None))
            if (record.Event is not ProgramCreationAttemptFenced)
                events.Add(record.Event);
        return events;
    }
}
