using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Remediation.Models;

/// <summary>The permanent mismatch bound to one exact closure admission, intent, root and generation.</summary>
public sealed record FindingClosureFailureProof(Uuid ProgramId, Uuid FindingId, string Reason, Uuid? ActionId,
    NativeFactReference Admission, ImmutableContentRef Intent, Uuid RootOperationId, long Generation);
