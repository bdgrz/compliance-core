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
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Handlers;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The shared half of every acquire pair of the engagement personal decision and acceptance processes: the source
///     is verified from the engagement owner, and a pinned source that is no longer eligible rejects the whole process
///     so the abort receiver fences authorization and every use, held or not, is settled as canceled.
/// </summary>
/// <typeparam name="TOwner">The source owner that embeds <see cref="SourceUseReservations" />.</typeparam>
/// <typeparam name="TRequest">The pair's authorize command.</typeparam>
abstract class EngagementUseAuthorizeHandler<TOwner, TRequest>(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, EngagementUseVerifier verifier)
    : AuthorizeSourceUseHandler<TOwner, TRequest>(reader, executor, content, clock)
    where TOwner : Aggregate, ISourceUseOwner
    where TRequest : ISourceUseAuthorization, IEngagementPersonalDecisionUse
{
    /// <summary>The command kind tagging the grant fact.</summary>
    protected abstract string CommandKind { get; }

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(TRequest request, CancellationToken ct) =>
        verifier.AuthorizeSourceAsync(request, CommandKind, ct);

    protected override ValueTask<Result<ReceiverOutcome>> RefuseAsync(TRequest request, SourceUseSource source,
        string reason, IExecutionContext context, CancellationToken ct) => ValueTask.FromResult(
        Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected(reason, null)));

    /// <summary>A pinned source that is not eligible any more fails the whole decision permanently.</summary>
    protected static Result Stale(string message) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message,
        false));

    /// <summary>A pinned source that is not visible yet is waited for.</summary>
    protected static Result Waiting(string message) => Result.Failure(new RequestError(RequestErrorKind.Conflict,
        message, true));
}
