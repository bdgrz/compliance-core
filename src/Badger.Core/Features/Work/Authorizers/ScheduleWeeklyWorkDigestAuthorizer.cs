using Cntryl.Portia;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.Work.Services;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Authorizers;

sealed class ScheduleWeeklyWorkDigestAuthorizer : IRequestAuthorizer<ScheduleWeeklyWorkDigest>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<ScheduleWeeklyWorkDigest> context,
        CancellationToken ct) => ValueTask.FromResult(
        WeeklyWorkDigestWorkerIdentity.IsNamed(context, WeeklyWorkDigest.SchedulerProcessId)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the named weekly digest scheduler may schedule member digests.")));
}
