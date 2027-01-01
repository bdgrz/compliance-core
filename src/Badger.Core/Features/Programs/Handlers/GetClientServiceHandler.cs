using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Queries;
using Badger.Features.Programs.Readers;
namespace Badger.Features.Programs.Handlers;

public sealed class GetClientServiceHandler(IClientServiceDirectoryReader directory,
    IAggregateReader reader)
    : IRequestHandler<GetClientService, ClientServiceView>
{
    public async ValueTask<Result<ClientServiceView>> HandleAsync(IRequestContext<GetClientService> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.MinimumRevision is < 1)
            return Result<ClientServiceView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The minimum revision must be positive."));
        var service = await directory.GetAsync(request.TenantId,
            request.ServiceId, ct).ConfigureAwait(false);
        if (request.MinimumRevision is { } minimum &&
            (service is null || service.Revision < minimum))
        {
            var current = await reader.HydrateAsync(new ClientService(request.TenantId,
                request.ServiceId), ct).ConfigureAwait(false);
            if (!current.IsCreated)
                return Result<ClientServiceView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The service was not found."));
            return Result<ClientServiceView>.Failure(new RequestError(RequestErrorKind.Conflict,
                current.Revision < minimum
                    ? $"The service source has not reached revision {minimum}."
                    : $"The service projection has not reached revision {minimum}."));
        }
        return service is null
            ? Result<ClientServiceView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The service was not found."))
            : Result<ClientServiceView>.Success(service);
    }
}
