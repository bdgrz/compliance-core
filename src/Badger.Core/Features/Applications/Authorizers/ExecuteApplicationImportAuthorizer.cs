using Cntryl.Portia;
using Badger.Features.Programs.Readers;
using Badger.Features.Applications.Commands;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Applications.Authorizers;

sealed class ExecuteApplicationImportAuthorizer : IRequestAuthorizer<ExecuteApplicationImport>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<ExecuteApplicationImport> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor) ? Result.Success : Result.Failure(
            new RequestError(RequestErrorKind.Forbidden, "Only the trusted system actor may execute an import.")));
}
