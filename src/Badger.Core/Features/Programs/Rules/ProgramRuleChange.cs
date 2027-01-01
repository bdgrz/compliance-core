using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Rules;

public sealed record ProgramRuleChange(string Kind, long Revision, ProgramContent? Content,
    Uuid? EditionId, ActorReference Actor, DateTimeOffset ChangedAt,
    string? Stage = null, ProgramStageSupport? StageSupport = null, string? Rationale = null);
