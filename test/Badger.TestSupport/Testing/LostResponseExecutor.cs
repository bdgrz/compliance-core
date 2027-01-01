using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
namespace Badger.Tests.Testing;

/// <summary>
///     Commits through the inner executor and then loses the response once, so the caller cannot tell whether the
///     append happened: the unknown append outcome a retry must resolve without writing twice.
/// </summary>
sealed class LostResponseExecutor(IAggregateExecutor inner) : IAggregateExecutor
{
    bool _lost;

    public async ValueTask<Result> ExecuteAsync<TAggregate>(TAggregate aggregate,
        Func<TAggregate, AggregateOutcome> operation, IExecutionContext context,
        CancellationToken ct = default) where TAggregate : Aggregate
    {
        var result = await inner.ExecuteAsync(aggregate, operation, context, ct);
        return Lose(result);
    }

    public async ValueTask<Result<TOut>> ExecuteAsync<TAggregate, TOut>(TAggregate aggregate,
        Func<TAggregate, AggregateOutcome<TOut>> operation, IExecutionContext context,
        CancellationToken ct = default) where TAggregate : Aggregate
    {
        var result = await inner.ExecuteAsync(aggregate, operation, context, ct);
        return Lose(result);
    }

    TResult Lose<TResult>(TResult result)
    {
        if (_lost)
            return result;
        _lost = true;
        throw new TimeoutException("The append response was lost.");
    }
}
