using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Queries;
using Badger.Features.MethodologyTemplates.Readers;
namespace Badger.Features.MethodologyTemplates.Handlers;

public sealed class GetTemplateApplicationHandler(TemplateApplicationReader applications)
    : IRequestHandler<GetTemplateApplication, TemplateApplicationView>
{
    public async ValueTask<Result<TemplateApplicationView>> HandleAsync(IRequestContext<GetTemplateApplication> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty || request.TemplateApplicationId == Uuid.Empty)
            return Result<TemplateApplicationView>.Failure(new RequestError(RequestErrorKind.Validation,
                "A template application read requires its tenant, program and application identity."));
        try
        {
            var snapshot = await applications.ReadAsync(request.TenantId, request.ProgramId,
                request.TemplateApplicationId, ct).ConfigureAwait(false);
            return snapshot.View is { } view ? Result<TemplateApplicationView>.Success(view)
                : Result<TemplateApplicationView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The template application was not found."));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<TemplateApplicationView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The template application's immutable content cannot be verified.",
                isTransient: exception is ImmutableContentUnavailableException));
        }
    }
}
