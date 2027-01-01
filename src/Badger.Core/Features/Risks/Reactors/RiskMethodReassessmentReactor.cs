using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Reactors;
/// <summary>
///     Raises M0-D10 method-change reassessment triggers when a later risk method version is published, one command per
///     assessed risk of the program. The first version has no predecessor, so it triggers nothing.
/// </summary>
public sealed partial class RiskMethodReassessmentReactor(
    IRequestBus bus,
    IAggregateReader reader,
    IRiskDraftDirectoryReader risks,
    RiskDraftListReadConsistency consistency, RiskMethodReader methods)
    : IReactor,
      IReactorHandler<RiskMethodVersionPublished>
{
    public const string WorkloadName = "RiskMethodReassessmentV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<RiskMethodVersionPublished> context,
        CancellationToken ct)
    {
        var source = context.Trigger;
        var stream = new RiskMethod(source.TenantId, source.ProgramId).Stream;
        if (context.Source.Stream.Realm != source.TenantId.ToString() || context.Source.Stream != stream)
            throw new ImmutableContentIntegrityException("A method reaction must originate from its exact tenant and program owner.");
        var snapshot = await methods.ReadAsync(source.TenantId, source.ProgramId, ct).ConfigureAwait(false);
        var actual = snapshot.Facts.SingleOrDefault(fact => fact.Metadata.EventId == source.Metadata.EventId);
        if (actual is null)
            throw new ImmutableContentUnavailableException("The exact method publication is not visible yet.");
        if (actual.Metadata != source.Metadata || NativeFactReference.Of(stream, actual) != NativeFactReference.Of(stream, source) ||
            ContentDigest.OfJson(actual) != ContentDigest.OfJson(source))
            throw new ImmutableContentIntegrityException("A method reaction differs from its exact committed publication.");
        var version = snapshot.GetVersion(actual.PublishedVersion)!;
        if (version.Version <= 1)
            return Result.Success;
        var reactionOutcome1 = await RiskReassessmentFanOut.SendAsync(bus, reader, risks, consistency, context, context.Trigger.Metadata.EventId,
            context.Trigger.TenantId, context.Trigger.ProgramId, RiskStates.MethodChanged,
            version.MethodVersionId.ToString(), version.PublishedAt, version.MethodVersionId, ct).ConfigureAwait(false);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        return Result.Success;
    }
}
