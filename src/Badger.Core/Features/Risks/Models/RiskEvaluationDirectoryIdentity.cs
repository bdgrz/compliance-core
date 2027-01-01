using Cntryl.Portia;
namespace Badger.Features.Risks.Models;

public sealed record RiskEvaluationDirectoryIdentity(Uuid TenantId, Uuid ProgramId, Uuid RiskId, long Revision, long NativeSequence);
