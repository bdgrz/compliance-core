using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Tests;
namespace Badger.Tests.E2E;

/// <summary>
///     Drives R2-01, R2-04, and R2-07 over HTTP against the broker: blockers, plan proposal and
///     independent approval, a failed attestation, and the reactor that converts it into a
///     finding, in both standalone and split API/worker hosts.
/// </summary>
[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ControlOperationE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRouteFailedAttestationToFindingGivenApprovedOperatingPlan(
        bool splitHosts)
    {
        // Arrange
        var applicationName = $"compliance-operations-{Guid.NewGuid():N}";
        using var worker = splitHosts ? BuildWorker(applicationName) : null;
        if (worker is not null)
            await worker.StartAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        await using var factory = E2EAppFactory.Create(broker, applicationName);
        var (ownerClient, outsiderClient) = CreateClients(factory, splitHosts);
        using var owner = ownerClient;
        using var outsider = outsiderClient;
        var ownerUserId = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(owner,
            $"operations-owner-{Guid.NewGuid():N}@example.com"), CultureInfo.InvariantCulture);
        await TenantInvitationTestSupport.LoginAsync(outsider,
            $"operations-outsider-{Guid.NewGuid():N}@example.com");
        var (tenantId, programId) = await CreateProgramAsync(owner);
        var tenant = Uuid.Parse(tenantId.ToString(), CultureInfo.InvariantCulture);
        var program = Uuid.Parse(programId.ToString(), CultureInfo.InvariantCulture);
        var ownerMemberId = RbacIds.Member(tenant, ownerUserId);
        var reviewerUserId = Uuid.CreateVersion4();
        var reviewerMemberId = RbacIds.Member(tenant, reviewerUserId);
        var controlId = ControlDraft.IdFor(tenant, program, "AC-E2E");
        var effectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-60);
        await SeedAsync(factory, new Member(tenant, reviewerUserId), member => member.Register());
        await SeedApprovedControlAsync(factory, tenant, program, controlId, ownerMemberId,
            effectiveFrom);
        var blocked = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/operating-blockers?program_id={programId}",
            page => page.GetProperty("items").EnumerateArray().Any(item =>
                item.GetProperty("kind").GetString() == "missing_plan"));

        // Act
        var planVersionId = Guid.NewGuid().ToString();
        using var proposal = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/control-operating-plan-versions/{planVersionId}", new
        {
            program_id = programId,
            control_id = controlId,
            expected_revision = 0,
            control_version_id = ControlVersionIds.Initial(controlId).ToString(),
            owner = new { kind = "member", id = ownerMemberId.ToString() },
            reviewer_member_id = reviewerMemberId.ToString(),
            cadence = new
            {
                kind = "recurring",
                frequency = "monthly",
                first_period_start = effectiveFrom,
                due_within_days = 5,
            },
            effective_from = effectiveFrom,
            rationale = "Owner runs the access review monthly.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        var proposed = await ReadAsync(proposal);
        using var selfApproval = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/operating-plan/proposals/{planVersionId}/approvals/{Guid.NewGuid()}", new { program_id = programId, expected_revision = 1, rationale = "Mine." }, cancellationToken: TestContext.Current.CancellationToken);
        await ControlOperatingSeed.ApproveAsync(factory.Services, tenant, program, controlId,
            Uuid.Parse(planVersionId, CultureInfo.InvariantCulture), Uuid.CreateVersion4(), "Approver",
            DateTimeOffset.UtcNow);
        using var missedResponse = await owner.ForTenant(tenantId).GetAsync($"/v1/control-occurrences?program_id={programId}&control_id={controlId}&state=missed", Xunit.TestContext.Current.CancellationToken);
        var missed = (await ReadAsync(missedResponse)).GetProperty("items")[0];
        var occurrenceId = missed.GetProperty("occurrence_id").GetString();
        using var attestation = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/occurrences/{occurrenceId}/attestations/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 0,
            result = "failed",
            performed_at = DateTimeOffset.UtcNow.AddMinutes(-5),
            notes = "Started the review.",
            rationale = "The access export tool was unavailable.",
            evidence = Array.Empty<object>(),
        }, cancellationToken: TestContext.Current.CancellationToken);
        var attested = await ReadAsync(attestation);
        using var selfReview = await owner.ForTenant(tenantId).PutAsJsonAsync($"/v1/controls/{controlId}/occurrences/{occurrenceId}/reviews/{Guid.NewGuid()}", new
        {
            program_id = programId,
            expected_revision = 2,
            attestation_id = attested.GetProperty("attestations")[0]
                    .GetProperty("attestation_id").GetString(),
            outcome = "approved",
            rationale = "Self review.",
        }, cancellationToken: TestContext.Current.CancellationToken);
        var findings = await WaitForAsync(owner.ForTenant(tenantId), $"/v1/findings?program_id={programId}",
            page => page.GetProperty("items").GetArrayLength() > 0);
        using var work = await owner.ForTenant(tenantId).GetAsync($"/v1/my-work?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var outsiderPlan = await outsider.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/operating-plan?program_id={programId}", Xunit.TestContext.Current.CancellationToken);
        using var otherProgram = await owner.ForTenant(tenantId).GetAsync($"/v1/controls/{controlId}/operating-plan?program_id={Guid.NewGuid()}", Xunit.TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, proposal.StatusCode);
        Assert.Equal("pending_approval", proposed.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, selfApproval.StatusCode);
        Assert.Contains(blocked.GetProperty("items").EnumerateArray(), item =>
            item.GetProperty("kind").GetString() == "missing_plan");
        Assert.Equal(HttpStatusCode.OK, attestation.StatusCode);
        Assert.Equal("submitted", attested.GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, selfReview.StatusCode);
        var finding = Assert.Single(findings.GetProperty("items").EnumerateArray());
        Assert.Equal("control_occurrence", finding.GetProperty("source").GetProperty("kind")
            .GetString());
        Assert.Equal("failed: The access export tool was unavailable.",
            finding.GetProperty("source").GetProperty("source_text").GetString());
        Assert.Equal(ownerMemberId.ToString(), finding.GetProperty("owner_member_id").GetString());
        Assert.Equal(HttpStatusCode.OK, work.StatusCode);
        Assert.Equal("owner", (await ReadAsync(work)).GetProperty("responsibilities")[0]
            .GetProperty("role").GetString());
        Assert.True(outsiderPlan.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden);
        Assert.Equal(HttpStatusCode.NotFound, otherProgram.StatusCode);
    }

    internal static (HttpClient Owner, HttpClient Outsider) CreateClients(
        WebApplicationFactory<Program> factory, bool splitHosts)
    {
        var priorHostMode = TestHostMode.Current;
        try
        {
            TestHostMode.Set(splitHosts ? "api" : "in-process");
            return (factory.CreateClient(), factory.CreateClient());
        }
        finally
        {
            TestHostMode.Set(priorHostMode);
        }
    }

    internal static async Task SeedApprovedControlAsync(WebApplicationFactory<Program> factory,
        Uuid tenantId, Uuid programId, Uuid controlId, Uuid ownerMemberId, DateOnly effectiveFrom)
    {
        var author = Uuid.CreateVersion4();
        var reviewId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        await SeedAsync(factory, new ControlRules(tenantId, controlId), control =>
        {
            var created = control.Create(programId, Uuid.CreateVersion4(), "AC-E2E",
                new ControlDraftContent("Access review", "Review access",
                    "Management reviews user access", "Monthly review.", ["Signed review"]),
                author, "Author", now);
            if (!created.IsSuccess)
                return Result.Failure(created.Error!);
            var failure = control.AssignResponsibility(new ResponsibilityScope("control",
                    controlId, ControlVersionIds.Initial(controlId), 1), Uuid.CreateVersion4(),
                ownerMemberId, ResponsibilityType.ControlOwner, author, "Author", now,
                now.AddMinutes(-1), null, []) ?? control.Review(programId, 1, reviewId, "accept",
                "Ok", Uuid.CreateVersion4(), "Reviewer", now) ?? control.Approve(programId, 1,
                Uuid.CreateVersion4(), reviewId, effectiveFrom, "Ready",
                new HashSet<Uuid> { ownerMemberId }, Uuid.CreateVersion4(), "Approver", now);
            return Command(failure);
        });
    }

    internal static Task SeedAsync(WebApplicationFactory<Program> factory, ProgramRules rules,
        Func<ProgramRules, Result> operation) => ProgramManagementServices.SeedAsync(factory.Services, rules, operation);

    internal static Task SeedAsync(WebApplicationFactory<Program> factory, ControlRules rules,
        Func<ControlRules, Result> operation) => ProgramManagementServices.SeedAsync(factory.Services, rules, operation);

    internal static async Task SeedAsync<TAggregate>(WebApplicationFactory<Program> factory,
        TAggregate aggregate, Func<TAggregate, Result> operation) where TAggregate : Aggregate
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>()
            .ExecuteAsync(aggregate, item => AggregateOutcome.Commit(operation(item)),
                new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    static Result Command(CommandFailure? failure) => failure is null
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict, failure.Message!));

    internal static async Task<(Guid TenantId, Guid ProgramId)> CreateProgramAsync(HttpClient owner)
    {
        using var tenant = await owner.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name = "Control operations tenant",
            slug = $"ops-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, tenant.StatusCode);
        var tenantId = Guid.Parse((await ReadAsync(tenant)).GetProperty("tenant_id").GetString()!);
        await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(owner, tenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var program = await owner.ForTenant(tenantId).PutAsJsonAsync(
                $"/v1/programs/{Uuid.CreateVersion4()}", new
                {
                    name = "SOC 2",
                    plan = new
                    {
                        target_readiness_date = (string?)null,
                        target_type_i_as_of_date = (string?)null,
                        target_type_ii_start_date = (string?)null,
                        target_type_ii_end_date = (string?)null,
                        readiness_advisor = (string?)null,
                        audit_firm = (string?)null,
                    },
                });
            if (program.StatusCode == HttpStatusCode.OK)
                return (tenantId, Guid.Parse((await ReadAsync(program))
                    .GetProperty("program_id").GetString()!));
            Assert.True(program.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await program.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }
        throw new TimeoutException("Program creation never became authorized after tenant bootstrap.");
    }

    internal static async Task<JsonElement> WaitForAsync(TenantHttpClient client, string path,
        Func<JsonElement, bool> ready)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync(path);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await ReadAsync(response);
                if (ready(body))
                    return body;
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"{path} never reached the expected state.");
    }

    IHost BuildWorker(string applicationName)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true)
            .AddWorkers();
        return builder.Build();
    }

    internal static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        (await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync()))
        .RootElement.Clone();
}
