using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Contracts;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.Risks.Commands;

/// <summary>Holds the accepted control treatment of a mitigated risk for one pending risk decision, so it cannot change first.</summary>
[Discriminator("bdgrz.risk-control-treatment.authorize-decision-use", 1)]
public sealed record AuthorizeRiskTreatmentDecisionUse(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent, Uuid SourceOwnerId,
    Uuid SourceContentEventId, long SourceRevision, Uuid ProgramId, Uuid RiskId, Uuid ControlId)
    : ISourceUseAuthorization, IRiskDecisionReceiver
{
    /// <summary>The source revision in the shared use protocol; a negative input cannot match a held revision.</summary>
    [JsonIgnore]
    public ulong ExpectedContentRevision => SourceRevision >= 0 ? (ulong)SourceRevision : ulong.MaxValue;

    Uuid IIdentifiedRequest.RequestId => CommandId;
}
