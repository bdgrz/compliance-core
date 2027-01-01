using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Events;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Providers.Aggregates;

/// <summary>
///     One immutable accepted-risk link, materialized from its admission on the gap. Its identity is the admitting
///     command id. The owner never changes the gap and never decides closure; it keeps the admission revision and
///     instant even if the gap closes or the acceptance expires later.
/// </summary>
public sealed class ProviderRiskAcceptance : Aggregate
{
    readonly Uuid _tenantId;
    readonly Uuid _linkId;
    ProviderCoverageGapRiskAcceptanceLinked? _linked;

    /// <summary>Opens the link, selecting the logical operation to resolve.</summary>
    public ProviderRiskAcceptance(Uuid tenantId, Uuid linkId, Uuid selectedLogicalId = default)
        : base(ProviderAssuranceStreams.RiskAcceptanceIdentity(tenantId, linkId),
            ProviderAssuranceStreams.RiskAcceptance(tenantId, linkId))
    {
        _tenantId = tenantId;
        _linkId = linkId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ProviderCoverageGapRiskAcceptanceLinked>(linked =>
        {
            Acceptance.Observe(linked);

            _linked = linked;
        });
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The link this owner holds.</summary>
    public Uuid LinkId => _linkId;

    /// <summary>The materialized link, once recorded.</summary>
    public ProviderCoverageGapRiskAcceptanceLinked? Linked => _linked;

    /// <summary>Materializes the immutable link under the receiver command that serves the admission.</summary>
    public Result Materialize(OperationProvenance operation, Uuid gapId, Uuid providerId, long gapAdmissionRevision,
        ImmutableContentRef acceptanceContent, ImmutableContentRef intent, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Owner != Stream || operation.RootOperationId != _linkId)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A link is materialized on its own stream for the command that admitted it."));
        if (_linked is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The risk acceptance link is already materialized."));
        RaiseEvent(new ProviderCoverageGapRiskAcceptanceLinked(_tenantId, gapId, providerId, _linkId,
            gapAdmissionRevision, acceptanceContent, operation, intent, null, operationResult));
        return Result.Success;
    }

    /// <summary>The provenance of a receiver operation: it copies the root header of the frozen intent.</summary>
    public OperationProvenance Provenance(Uuid commandId, string commandKind, Uuid causationEventId,
        DurableIntentHeader header, DateTimeOffset acceptedAt) =>
        new(commandId, header.RootOperationId, causationEventId, commandKind, header.OriginalActor, Stream,
            header.Episode, header.OriginalExpectedRevision, header.AuthoredIntentSha256, acceptedAt, Stream, Stream);
}
