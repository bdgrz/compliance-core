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
