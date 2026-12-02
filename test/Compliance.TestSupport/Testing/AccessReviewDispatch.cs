using Bdgrz.Compliance.Features.AccessReviews.Commands;
using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;

namespace Bdgrz.Compliance.Tests.Testing;

static class AccessReviewDispatch
{
    internal static bool IsPersonalDecision(IRequestBase request) => request is AcceptAccessPopulation or
        ApproveAccessExpectation or ExemptAccessExpectation or ExemptMissingAccessPopulation or
        RecordAccessDecision or RecordBulkAccessDecision or ExemptAccessRemediation or CompleteAccessReviewCampaign;

    internal static async Task<Result<T>> SendHttpAsync<T>(IServiceProvider provider, Uuid user, IRequest<T> request, RequestMetadata? metadata = null)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            new RequestDispatchContext(ProgramManagementServices.Actor(user),
                new HttpInvocation("POST", "/synthetic/access-review/decision", "/synthetic/access-review/decision", "synthetic"), metadata), CancellationToken.None);
    }
}
