using Cntryl.Portia;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.Work.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Authorizers;

sealed class DeliverWeeklyWorkDigestAuthorizer : IRequestAuthorizer<DeliverWeeklyWorkDigest>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<DeliverWeeklyWorkDigest> context,
        CancellationToken ct) => ValueTask.FromResult(
        WeeklyWorkDigestWorkerIdentity.IsNamed(context, WeeklyWorkDigest.DeliveryProcessId)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the named weekly digest delivery worker may request an email attempt.")));
}
