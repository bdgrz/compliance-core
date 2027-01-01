using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Testing;

/// <summary>Native source fixtures; explicit imported version identities remain test inputs, never a public callback.</summary>
static class EvaluationPlanSeeds
{
    public static async Task WriteAsync(IServiceProvider provider, ControlEvaluationPlanVersionView version)
    {
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var content = services.GetRequiredService<IImmutableContentStore>();
        var body = await NativeContent.WriteAsync(content, version.TenantId, ControlEvaluationPlanReader.VersionSchema, version);
        var frozen = await NativeContent.FreezeAsync(content, version.TenantId, ControlEvaluationPlanReader.VersionSchema, version);
        var first = await FirstResponses.FreezeAsync(content, version.TenantId.ToString(), frozen.Response);
        var owner = new ControlEvaluationPlan(version.TenantId, version.ProgramId, version.ControlId, version.PlanVersionId);
        var operation = RootOperation.Provenance(version.PlanVersionId, nameof(DefineControlEvaluationPlan), owner.Stream,
            version.Author, version.Version - 1, ContentDigest.OfJson(version), version.DefinedAt) with
        { FirstOwner = owner.Stream };
        var result = await services.GetRequiredService<IAggregateExecutor>().ExecuteAsync(owner,
            current => AggregateOutcome.Commit(current.Define(operation, version.ControlVersionId, body, first, frozen.Result)),
            new RequestDispatchContext(RequestActor.System));
        Assert.True(result.IsSuccess, result.Error?.Message);
    }
}
