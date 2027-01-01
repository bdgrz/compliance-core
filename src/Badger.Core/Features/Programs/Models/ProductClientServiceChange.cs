using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Programs.Models;

public sealed record ProductClientServiceChange(string Kind, long Revision, Uuid ProgramId,
    ProductClientServiceContent? Content, string? Rationale, ActorReference Actor, DateTimeOffset ChangedAt);
