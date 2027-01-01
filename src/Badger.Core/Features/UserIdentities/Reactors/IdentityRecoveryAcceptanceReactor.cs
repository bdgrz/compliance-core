using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Reactors;
/// <summary>
///     Starts the identity recovery process when a challenge is claimed on an email address. The record exists, with
///     the frozen intent and both identity slots as its canonical targets, before the source checkpoint advances.
/// </summary>
public sealed partial class IdentityRecoveryAcceptanceReactor(ProcessRootReaction process)
    : IReactor,
      IReactorHandler<IdentityRecoveryChallengeClaimed>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<IdentityRecoveryChallengeClaimed> context, CancellationToken ct)
    {
        var claimed = context.Trigger;
        await process.StartAsync(IdentityRecoveryProcess.Name, context, claimed.Intent,
            [claimed.OldIdentityId.ToString(), claimed.ReplacementIdentityId.ToString()],
            IdentityRecoveryReactors.Acceptance, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
