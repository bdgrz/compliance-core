using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
namespace Badger.Features.Versioning.Services;

static class CommandFailureRequestAdapter
{
    public static AggregateOutcome ToOutcome(CommandFailure? failure) =>
        failure is null
            ? AggregateOutcome.Commit(Result.Success)
            : AggregateOutcome.Discard(Result.Failure(ToRequestError(failure)));

    public static AggregateOutcome<T> ToOutcome<T>(CommandFailure? failure, T value) =>
        failure is null
            ? AggregateOutcome.Commit(Result<T>.Success(value))
            : AggregateOutcome.Discard(Result<T>.Failure(ToRequestError(failure)));

    internal static RequestError ToRequestError(this CommandFailure failure) => failure.Code switch
    {
        CommandFailureCode.MissingRecord => new(RequestErrorKind.NotFound, failure.Message!),
        CommandFailureCode.StateConflict => new(RequestErrorKind.Conflict, failure.Message!),
        CommandFailureCode.InvalidContent => new(RequestErrorKind.Validation, failure.Message!),
        CommandFailureCode.ActorProhibited => new(RequestErrorKind.Forbidden, failure.Message!),
        CommandFailureCode.VersionConflict => failure.Version!.ToRequestError(),
        _ => throw new ArgumentOutOfRangeException(nameof(failure)),
    };
}
