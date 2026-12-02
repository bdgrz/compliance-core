using Cntryl.Portia;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Content.Contracts;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.Kernel.Services;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Services;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Responsibilities.Models;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.Risks.Models;
using Bdgrz.Compliance.Features.Risks.Rules;
using Bdgrz.Compliance.Features.Risks.Services;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Features.Risks.Aggregates;
using Bdgrz.Compliance.Features.Risks.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.Testing;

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
