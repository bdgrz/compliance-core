using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.PolicyDistribution.Models;

namespace Badger.Features.PolicyDistribution.Queries;

[Discriminator("bdgrz.policy.acknowledgement-wording.get", 1)]
public sealed record GetAcknowledgementWording(Uuid TenantId)
    : IRequest<AcknowledgementWordingView>, ITenantAccessRequest, ICallable;
