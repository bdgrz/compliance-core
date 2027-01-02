using Cntryl.Portia;
using Badger.Features.Content.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.SourceFacts.Contracts;
namespace Badger.Features.Remediation.Reactors;

/// <summary>Settles every source use of the exact review fenced by a committed proposal withdrawal.</summary>
sealed partial class FindingClosureWithdrawalReactor(IImmutableContentStore content, ISourceFactResolver sources, FindingClosureVerifier verifier, FindingClosureFences fences)
    : IReactor,
        IReactorHandler<FindingClosureWithdrawn>
{
    public const string WorkloadName = "FindingClosureWithdrawalV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<FindingClosureWithdrawn> context, CancellationToken ct)
    {
        var withdrawn = context.Trigger;
        var owner = new FindingAggregate(withdrawn.TenantId, withdrawn.ProgramId, withdrawn.FindingId);
        var sourceVerification = await FindingReactorSources.VerifyAsync(sources, content, context, owner.Stream, ct)
            .ConfigureAwait(false);
        if (!sourceVerification.IsSuccess)
            return sourceVerification;
        if (withdrawn.CanceledReview is not { } review)
            return Result.Success;
        var source = NativeFactReference.Of(context.Source.Stream, withdrawn);
        var closure = await verifier.VerifyTerminalAsync(source, review.Intent, review.RootOperationId,
            Uuid.CreateVersion5(withdrawn.Metadata.EventId, nameof(FindingClosureWithdrawalReactor)), ct).ConfigureAwait(false);
        if (closure.Error is not null)
            return Result.Failure(closure.Error);
        var settled = await fences.SettleCanceledAsync(closure, source, review.Admission, review.Intent, context, ct).ConfigureAwait(false);
        return settled.IsSuccess ? Result.Success : Result.Failure(settled.Error!);
    }
}
