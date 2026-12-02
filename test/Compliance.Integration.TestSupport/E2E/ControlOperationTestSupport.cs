using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Boundaries.Rules;
using Bdgrz.Compliance.Features.Commitments.Rules;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Controls.Rules;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Models;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Programs.Rules;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Responsibilities.Models;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.UserIdentities.Models;
using Bdgrz.Compliance.Features.Versioning.Models;
using Bdgrz.Compliance.Features.Work.Models;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.Controls.Aggregates;
using Bdgrz.Compliance.Features.Controls.Models;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Incidents.Commands;
using Bdgrz.Compliance.Features.MethodologyTemplates.Events;
using Bdgrz.Compliance.Features.Providers.Projections;
using Bdgrz.Compliance.Features.Responsibilities.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Authorizers;
using Bdgrz.Compliance.Features.Work.Commands;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.E2E;

static class ControlOperationTestSupport
{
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

}
