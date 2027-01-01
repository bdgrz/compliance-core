using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Risks.Models;

/// <summary>
///     The authored completion review frozen at admission: the program and risk of the action, the outcome, the
///     normalized rationale, the reviewer and, when the reviewer needed one, the waiver identity with the exact
///     separation-of-duties waiver proof that authorizes it. The decision id is the root operation id.
/// </summary>
public sealed record RiskActionReviewDecision(Uuid DecisionId, Uuid ProgramId, Uuid RiskId, string Outcome,
    string Rationale, Uuid ReviewerMemberId, ActorReference Reviewer, DateTimeOffset DecidedAt,
    Uuid? SeparationOfDutiesWaiverId, ImmutableContentRef? WaiverProof);
