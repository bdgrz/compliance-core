using Cntryl.Portia;
using Badger.Features.AccessControl.Models;

namespace Badger.Features.PolicyDistribution.Models;

public sealed record AcknowledgementWordingView(Uuid TenantId, long Revision, string Wording,
    ActorReference? SetBy, DateTimeOffset? SetAt);
