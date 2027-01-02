using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Controls.Events;

/// <summary>
///     Designates, or clears with a null <c>PersonId</c>, the governed workforce person who owns
///     one exact pending control revision. The person need not sign in. The signed-in recording
///     actor is kept separate, and <c>LinkedMemberIds</c> is snapshotted only to apply
///     owner-based separation of duties; it never grants access.
/// </summary>
[Discriminator("bdgrz.control.owner_person.designated", 2)]
public sealed record ControlOwnerPersonDesignated(Uuid TenantId, Uuid ProgramId,
    Uuid ControlId, Uuid VersionId, long Revision, Uuid DesignationId, Uuid? PersonId,
    IReadOnlyList<Uuid> LinkedMemberIds, string Rationale, Uuid ActorMemberId, ActorReference Actor,
    DateTimeOffset DesignatedAt) : DomainEvent, IControlFact
{
    /// <summary>The exact native acceptance and immutable original result.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OperationProvenance Operation { get; init; } = default!;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableContentRef? FirstResponse { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableContentRef? OperationResult { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ControlAuthorityHeader Header { get; init; } = default!;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableContentRef Change { get; init; } = default!;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImmutableContentRef Authority { get; init; } = default!;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long NativeSequence { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int ChangeCount { get; init; }
}
