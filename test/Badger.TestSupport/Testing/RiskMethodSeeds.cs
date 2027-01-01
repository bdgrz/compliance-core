using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Rules;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

static class RiskMethodSeeds
{
    public static async Task<RiskMethod> OwnerAsync(IImmutableContentStore content, RiskMethodRules rules)
    {
        var owner = new RiskMethod(rules.TenantId, rules.ProgramId);
        foreach (var version in rules.Versions)
            await ApplyAsync(content, owner, version);
        return owner;
    }

    public static async Task AppendAsync(IAggregateReader reader, IAggregateWriter writer,
        IImmutableContentStore content, RiskMethodRules rules)
    {
        var owner = await reader.HydrateAsync(new RiskMethod(rules.TenantId, rules.ProgramId));
        foreach (var version in rules.PendingVersions)
        {
            await ApplyAsync(content, owner, version);
            await writer.SaveAsync(owner, new RequestDispatchContext(RequestActor.System));
        }
    }

    static async Task ApplyAsync(IImmutableContentStore content, RiskMethod owner, RiskMethodVersionView version)
    {
        var request = new PublishRiskMethodVersion(version.TenantId, version.ProgramId, version.Version - 1,
            version.LikelihoodScale, version.ImpactScale, version.AppetiteThreshold);
        var operation = RootOperation.Provenance(((IIdentifiedRequest)request).RequestId, nameof(PublishRiskMethodVersion),
            owner.Stream, version.PublishedBy, request.ExpectedVersion, AuthoredIntentDigest.Compute(request), version.PublishedAt)
            with
        { FirstOwner = owner.Stream };
        var body = await NativeContent.WriteAsync(content, version.TenantId, RiskMethodContent.Schema,
            new RiskMethodPublicationContent(request, version));
        var response = await NativeContent.FreezeAsync(content, version.TenantId, RiskMethodContent.ResultSchema, version);
        var first = await FirstResponses.FreezeAsync(content, version.TenantId.ToString(), response.Response);
        var outcome = owner.Append(operation, body, first, response.Result);
        Assert.True(outcome.IsSuccess, outcome.Error?.Message);
    }
}
