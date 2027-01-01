using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.UserIdentities.Models;

/// <summary>The exact finalized target cut a receiver or root prepared before append.</summary>
sealed record IdentityOwnerPreparationCut(ulong Version, ulong PhysicalPosition, string? Digest, string? MetadataDigest)
{
    public static IdentityOwnerPreparationCut Of(Aggregate owner) => new(owner.Version, owner.CommittedStreamPosition,
        owner switch
        {
            UserIdentity identity => identity.ReplayCut.Digest,
            EmailAddress address => address.ReplayCut.Digest,
            _ => null,
        }, owner switch
        {
            UserIdentity identity => identity.ReplayCut.MetadataDigest,
            EmailAddress address => address.ReplayCut.MetadataDigest,
            _ => null,
        });

    public Result Require(Aggregate owner) => this == Of(owner)
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict,
            "The identity target changed after preparation; retry against its current finalized cut.", true));
}
