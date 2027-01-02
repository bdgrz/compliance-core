using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.PolicyDistribution.Queries;
namespace Badger.Features.Controls.Models;

/// <summary>
///     Designates, or clears with a null <c>PersonId</c>, the governed workforce person who owns
///     one exact pending control revision. The person need not sign in. The signed-in recording
///     actor is kept separate, and <c>LinkedMemberIds</c> is snapshotted only to apply
///     owner-based separation of duties; it never grants access.
/// </summary>
public sealed record ControlOwnerPersonDesignatedContent(Uuid TenantId, Uuid ProgramId,
    Uuid ControlId, Uuid VersionId, long Revision, Uuid DesignationId, Uuid? PersonId,
    IReadOnlyList<Uuid> LinkedMemberIds, string Rationale, Uuid ActorMemberId, ActorReference Actor,
    DateTimeOffset DesignatedAt) : IControlMutationContent;
