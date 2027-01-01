using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     A live team assignment proven by native facts: the member, the membership episode it was made for, the
///     assignment fact itself, the assignment generation and the owner revision after its last fact.
/// </summary>
/// <param name="MemberId">The assigned member.</param>
/// <param name="MembershipEpisodeId">The membership episode the assignment was made for.</param>
/// <param name="AssignmentEventId">The assignment fact that opened this episode.</param>
/// <param name="Generation">The number of assignments ever made on the owner, including this one.</param>
/// <param name="Revision">The owner revision after its last fact.</param>
sealed record TeamAssignmentSource(Uuid MemberId, Uuid MembershipEpisodeId, Uuid AssignmentEventId, ulong Generation,
    ulong Revision);
