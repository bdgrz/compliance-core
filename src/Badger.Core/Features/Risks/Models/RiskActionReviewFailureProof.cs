using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Models;

/// <summary>An exact admitted review that cannot decide, with its authoritative reason and affected frozen evidence.</summary>
public sealed record RiskActionReviewFailureProof(Uuid ProgramId, Uuid RiskId, Uuid ActionId, string Reason,
    Uuid? EvidenceRequestId, NativeFactReference Admission, Uuid OperationId, long Generation, ImmutableContentRef Intent);
