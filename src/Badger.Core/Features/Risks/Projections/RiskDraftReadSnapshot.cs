using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Risks.Rules;
using Badger.Features.Risks.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Projections;

public sealed record RiskDraftReadSnapshot(RiskDraft Owner, RiskDraftRules Rules, RiskDraftRevisionView? Current)
{
    public bool IsCreated => Current is not null;
    public RiskDraftView? View => Current is null ? null : RiskDraftFactContent.View(Current);
}
