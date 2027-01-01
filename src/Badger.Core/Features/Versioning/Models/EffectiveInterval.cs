using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
namespace Badger.Features.Versioning.Models;

/// <summary>A half-open effective interval for one immutable approved version.</summary>
public readonly record struct EffectiveInterval
{
    public DateOnly From { get; }
    public DateOnly? UntilExclusive { get; }

    public EffectiveInterval(DateOnly from, DateOnly? untilExclusive)
    {
        if (untilExclusive is { } until && !CanFollow(from, until))
            throw new ArgumentOutOfRangeException(nameof(untilExclusive),
                "An effective interval must end after it begins.");
        From = from;
        UntilExclusive = untilExclusive;
    }

    public bool Contains(DateOnly date) => date >= From &&
        (UntilExclusive is null || date < UntilExclusive);

    public static bool CanFollow(DateOnly previousFrom, DateOnly nextFrom) =>
        nextFrom > previousFrom;
}
