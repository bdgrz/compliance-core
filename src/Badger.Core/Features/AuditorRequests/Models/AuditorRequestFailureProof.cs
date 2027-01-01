using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>The authoritative permanent proof mismatch that ended a pending resolution, and the response it concerns.</summary>
public sealed record AuditorRequestFailureProof(Uuid ProgramId, Uuid RequestId, string Reason, Uuid? ResponseId,
    Uuid RootOperationId, long Generation, NativeFactReference Admission, ImmutableContentRef Intent);
