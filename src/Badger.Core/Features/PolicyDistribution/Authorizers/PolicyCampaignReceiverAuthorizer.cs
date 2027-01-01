using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.PolicyDistribution.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.PolicyDistribution.Authorizers;

/// <summary>Only the trusted process worker may dispatch participant and campaign closure receivers.</summary>
sealed class PolicyCampaignReceiverAuthorizer : IRequestAuthorizer<IPolicyCampaignReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IPolicyCampaignReceiver> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the internal campaign processes may dispatch participant and closure receivers.")));
}
