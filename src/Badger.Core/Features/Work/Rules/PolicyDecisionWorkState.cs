using Cntryl.Portia;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Rules;

public sealed record PolicyDecisionWorkState(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    long SourceRevision, AccountableWorkItemView[] Items);
