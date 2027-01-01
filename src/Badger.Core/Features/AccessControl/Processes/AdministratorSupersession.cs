using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
namespace Badger.Features.AccessControl.Processes;

/// <summary>
///     Decides, from the target owner's own history, whether an apply step is not there yet, proven superseded by a
///     later episode, or free to proceed. Only a proven later episode or closed assignment supersedes; absence of the
///     dependency is a transient wait.
/// </summary>
static class AdministratorSupersession
{
    /// <summary>The wait or supersession a member target implies for the episode, or null to proceed.</summary>
    public static Result<ReceiverOutcome>? Of(Member member, Uuid episode)
    {
        if (member.Version == 0)
            return AdministratorReceiverSupport.Wait("The member is not available yet.");
        if (member.MembershipEpisodeId != episode)
            return AdministratorReceiverSupport.Superseded("A later membership episode replaced this one.");
        return member.IsRegistered
            ? default(Result<ReceiverOutcome>?)
            : AdministratorReceiverSupport.Superseded("The membership episode already ended.");
    }

    /// <summary>The wait or supersession an assignment target implies for the episode, or null to proceed.</summary>
    public static Result<ReceiverOutcome>? Of(TeamMember assignment, Uuid episode)
    {
        if (assignment.Version == 0)
            return AdministratorReceiverSupport.Wait("The administrators-team assignment is not available yet.");
        if (!assignment.IsAssigned)
            return AdministratorReceiverSupport.Superseded("The administrators-team assignment already closed.");
        return assignment.MembershipEpisodeId == episode
            ? default(Result<ReceiverOutcome>?)
            : AdministratorReceiverSupport.Superseded("A later membership episode replaced this assignment.");
    }

    /// <summary>The wait or supersession the guard's ordering implies for a restoration, or null to proceed.</summary>
    public static Result<ReceiverOutcome>? Of(GateDecision gate) => gate switch
    {
        GateDecision.Wait => AdministratorReceiverSupport.Wait("An earlier withdrawal of this episode is unfinished."),
        GateDecision.Superseded => AdministratorReceiverSupport.Superseded("A later withdrawal replaced this restoration."),
        _ => default(Result<ReceiverOutcome>?),
    };
}
