using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Readiness.Models;

/// <summary>The exact admitted decision and frozen gap that authoritatively failed; incompatible unbound v1 is refused.</summary>
public sealed record ReadinessDecisionFailureProof(Uuid ProgramId, Uuid AssessmentId, string Reason, Uuid? GapId,
    NativeFactReference Admission, Uuid OperationId, long Generation, ImmutableContentRef Intent);
