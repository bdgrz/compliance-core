using System.Globalization;
using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Models;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Evaluations.Tests;

[Trait("Category", "WebIntegration")]
public sealed class EvaluationScopeNativeHttpTests
{
    [Fact]
    public async Task ShouldReturnFrozenPlanBytesGivenExistingPostContractWithDerivedIdentity()
    {
        // Arrange
        await using var source = new ControlSourceFixture();
        var tracked = new TrackedContent(source.Content);
        await using var factory = Factory(source, tracked);
        using var client = factory.CreateClient();
        var user = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "plan-native@example.test"), CultureInfo.InvariantCulture);
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var control = ControlDraft.IdFor(tenant, program, "PLAN-NATIVE");
        await source.SeedProgramAsync(tenant, program, user);
        var ownerMember = Uuid.CreateVersion4();
        var rules = new ControlRules(tenant, control);
        Assert.True(rules.Create(program, Uuid.CreateVersion4(), "PLAN-NATIVE",
            new ControlDraftContent("Review", "Objective", "Control description", "Narrative", ["Signed record"]),
            Uuid.CreateVersion4(), "Author", source.Clock.Now).IsSuccess);
        Assert.Null(rules.AssignResponsibility(new ResponsibilityScope("control", control, rules.DraftVersionId, 1),
            Uuid.CreateVersion4(), ownerMember, ResponsibilityType.ControlOwner, Uuid.CreateVersion4(), "Manager",
            source.Clock.Now, source.Clock.Now, null, []));
        var review = Uuid.CreateVersion4();
        Assert.Null(rules.Review(program, 1, review, "accept", "Independent review", Uuid.CreateVersion4(), "Reviewer", source.Clock.Now));
        Assert.Null(rules.Approve(program, 1, Uuid.CreateVersion4(), review, DateOnly.FromDateTime(source.Clock.Now.UtcDateTime),
            "Approved", new HashSet<Uuid> { ownerMember }, Uuid.CreateVersion4(), "Approver", source.Clock.Now));
        await source.SeedAsync(rules);
        var version = Assert.Single(rules.ReadVersions()).VersionId;
        var route = $"/v1/controls/{control}/evaluation-plan/versions";
        var steps = new[] { new EvaluationProcedureStep("design", "inspection",
            [new EvaluationInspectedItem("control", control.ToString(), version.ToString())], "The exact approved control is implemented.") };
        var body = new Dictionary<string, object>
        {
            ["program_id"] = program,
            ["control_version_id"] = version,
            ["expected_version"] = 0,
            ["objective"] = "Review exact original sources",
            ["steps"] = JsonSerializer.SerializeToElement(steps, ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(IReadOnlyList<EvaluationProcedureStep>))!),
            ["tester_independence_required"] = false,
        };

        // Act
        using var first = await client.ForTenant(tenant).PostAsJsonAsync(route, body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccessStatusCode, await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var firstDescriptorReads = tracked.DescriptorReads;
        using var retry = await client.ForTenant(tenant).PostAsJsonAsync(route, body, cancellationToken: TestContext.Current.CancellationToken);
        var owner = await source.Reader.HydrateAsync(new ControlEvaluationPlan(tenant, program, control), TestContext.Current.CancellationToken);
        var fact = Assert.IsType<ControlEvaluationPlanVersionDefined>(owner.Latest);
        var descriptor = await FirstResponses.ReplayAsync(source.Content, tenant.ToString(), fact.FirstResponse!, TestContext.Current.CancellationToken);
        var expected = await source.Content.ReadVerifiedAsync(tenant.ToString(), Assert.IsType<StandardResponseBody>(descriptor.Body).Content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.True(firstDescriptorReads > 0, "The first HTTP response did not re-read its native frozen descriptor.");
        Assert.Equal(expected.ToArray(), await first.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(expected.ToArray(), await retry.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(1, owner.Revision);
        using var anonymous = factory.CreateClient();
        using var denied = await anonymous.ForTenant(tenant).PostAsJsonAsync(route, body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    [Fact]
    public async Task ShouldReturnFrozenPersonalScopeBytesGivenExistingPostContractWithDerivedIdentity()
    {
        // Arrange
        await using var source = new ControlSourceFixture();
        var tracked = new TrackedContent(source.Content);
        await using var factory = Factory(source, tracked);
        using var client = factory.CreateClient();
        var user = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "scope-native@example.test"), CultureInfo.InvariantCulture);
        var tenant = Uuid.CreateVersion4();
        var application = Uuid.CreateVersion4();
        var instance = Uuid.CreateVersion4();
        var registrant = Uuid.CreateVersion4();
        await source.Executor.ExecuteAsync(new DeclaredApplication(tenant, application), current =>
            AggregateOutcome.Commit(current.Declare("Payroll", "Run payroll", null, registrant, "Registrant", source.Clock.Now)),
            new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        await source.Executor.ExecuteAsync(new DeclaredSystemInstance(tenant, instance), current =>
            AggregateOutcome.Commit(current.Declare(application, "Production", "production", null, null,
                registrant, "Registrant", source.Clock.Now)), new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var route = $"/v1/applications/{application}/system-instances/{instance}/access-review-scope-decisions";
        var body = new Dictionary<string, object>
        {
            ["expected_system_instance_revision"] = 1,
            ["expected_decision_count"] = 0,
            ["decision"] = "included",
            ["reason"] = "Production data",
            ["effective_from"] = DateTimeOffset.UtcNow,
        };

        // Act
        using var first = await client.ForTenant(tenant).PostAsJsonAsync(route, body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccessStatusCode, await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var firstDescriptorReads = tracked.DescriptorReads;
        using var retry = await client.ForTenant(tenant).PostAsJsonAsync(route, body, cancellationToken: TestContext.Current.CancellationToken);
        var owner = await source.Reader.HydrateAsync(new SystemInstanceAccessReviewScope(tenant, instance), TestContext.Current.CancellationToken);
        var fact = Assert.IsType<AccessReviewScopeDecided>(owner.Latest);
        var descriptor = await FirstResponses.ReplayAsync(source.Content, tenant.ToString(), fact.FirstResponse!, TestContext.Current.CancellationToken);
        var expected = await source.Content.ReadVerifiedAsync(tenant.ToString(), Assert.IsType<StandardResponseBody>(descriptor.Body).Content, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.True(firstDescriptorReads > 0, "The first personal HTTP response did not re-read its native frozen descriptor.");
        Assert.Equal(expected.ToArray(), await first.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(expected.ToArray(), await retry.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(RbacIds.Member(tenant, user).ToString(), fact.Operation.Actor.Id);
        Assert.Equal(1, owner.Revision);
        using var anonymous = factory.CreateClient();
        using var denied = await anonymous.ForTenant(tenant).PostAsJsonAsync(route, body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
    }

    static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Factory(ControlSourceFixture source,
        TrackedContent tracked) => ProviderHttpMcpTests.CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
    {
        services.RemoveAll<IEventStore>();
        services.RemoveAll<IDomainEventReader>();
        services.RemoveAll<IImmutableContentStore>();
        services.RemoveAll<IPermissionAuthorizer>();
        services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(true));
        services.AddSingleton<IEventStore>(source.Events);
        services.AddSingleton<IDomainEventReader>(source.Events);
        services.AddSingleton<IImmutableContentStore>(tracked);
    }));

    sealed class TrackedContent(IImmutableContentStore inner) : IImmutableContentStore
    {
        public int DescriptorReads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            if (reference.Schema == FirstResponses.Schema)
                DescriptorReads++;
            return inner.ReadVerifiedAsync(realm, reference, ct);
        }
    }
}
