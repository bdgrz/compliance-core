using Cntryl.Portia;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>The attributable reason a resolved request was reopened.</summary>
public sealed record AuditorRequestReopenContent(string Reason, Uuid ActorMemberId, string ActorDisplay,
    DateTimeOffset At);
