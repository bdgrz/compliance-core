using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Services;

namespace Badger.Features.MethodologyTemplates.Handlers;

public sealed class AcceptTemplateContributionHandler : IRequestHandler<AcceptTemplateContribution>
{
    public AcceptTemplateContributionHandler(MethodologyTemplateContributionOperations operations)
    {
        ArgumentNullException.ThrowIfNull(operations);
    }

    public ValueTask<Result> HandleAsync(IRequestContext<AcceptTemplateContribution> context, CancellationToken ct) =>
        ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
            "Client contribution commands are retired. Author platform methodology directly without client source content.")));
}
