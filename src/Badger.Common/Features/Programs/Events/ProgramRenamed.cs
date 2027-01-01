using System.Globalization;
using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
using Badger.Features.Proofs.Models;

namespace Badger.Features.Programs.Events;

[Discriminator("bdgrz.program.renamed", 1)]
public sealed record ProgramRenamed(Uuid TenantId, Uuid ProgramId, long Revision,
    string PreviousName, string Name, ImmutableContentRef PreviousContent, ImmutableContentRef Content, DateTimeOffset ChangedAt, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, ulong NativeSequence, int ChangeCount)
    : DomainEvent, IProgramFact
{
    [JsonIgnore]
    public ActorReference Actor => Operation.Actor;
    [JsonIgnore]
    public Uuid ActorMemberId => Uuid.TryParse(Actor.Id, CultureInfo.InvariantCulture, out var member) ? member : Uuid.Empty;
    [JsonIgnore]
    public string ActorDisplay => Actor.Display;
}
