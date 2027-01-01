using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Handlers;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The shared half of every settle pair of the engagement personal decision and acceptance processes. The terminal
///     fact is resolved from the engagement owner: an authorization or a recorded acceptance requires
///     <c>irreversible_decision</c>, a cancellation or a rejection requires <c>canceled</c>. A missing terminal fact is a
///     transient wait, never an inferred cancellation.
/// </summary>
/// <typeparam name="TOwner">The source owner that embeds <see cref="SourceUseReservations" />.</typeparam>
/// <typeparam name="TRequest">The pair's settle command.</typeparam>
abstract class EngagementUseSettleHandler<TOwner, TRequest>(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, EngagementUseVerifier verifier)
    : SettleSourceUseHandler<TOwner, TRequest>(reader, executor, content, clock)
    where TOwner : Aggregate, ISourceUseOwner
    where TRequest : ISourceUseSettlement, IEngagementPersonalDecisionUse
{
    /// <summary>The command kind tagging the settlement fact.</summary>
    protected abstract string CommandKind { get; }

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(TRequest request, CancellationToken ct) =>
        verifier.SettleSourceAsync(request, CommandKind, ct);
}
