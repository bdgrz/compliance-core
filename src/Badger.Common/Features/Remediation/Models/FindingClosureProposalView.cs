using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Remediation.Models;

/// <summary>The exact current closure proposal revision awaiting personal review.</summary>
public sealed record FindingClosureProposalView(Uuid ClosureId, long ProposalRevision, FindingClosureTerms Terms,
    IReadOnlyList<Uuid> ActionsReliedOn, ActorReference ProposedBy, DateTimeOffset ProposedAt, IReadOnlyList<Uuid>? Authors = null);
