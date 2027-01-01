using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Commands;

[Discriminator("bdgrz.risk.method.publish", 1)]
public sealed record PublishRiskMethodVersion(Uuid TenantId, Uuid ProgramId,
    long ExpectedVersion, IReadOnlyList<string> LikelihoodScale,
    IReadOnlyList<string> ImpactScale, int? AppetiteThreshold = null)
    : IRequest<PortiaCreateOutcome<RiskMethodVersionView>>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    // One publication can occupy an original version slot. Scope and original gate form its retry identity.
    Uuid IIdentifiedRequest.RequestId => Uuid.CreateVersion5(
        Uuid.CreateVersion5(TenantId, $"risk-method:{ProgramId}"),
        "publish-version:" + ExpectedVersion.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
