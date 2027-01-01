using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Providers.Projections;
namespace Badger.Features.MethodologyTemplates.Handlers;

public sealed class ApplyMethodologyTemplateHandler(TemplateApplicationOperations operations,
    MethodologyTemplateReader templates) : IRequestHandler<ApplyMethodologyTemplate>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ApplyMethodologyTemplate> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TemplateVersion <= 0 || string.IsNullOrWhiteSpace(request.ApplicationKey))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An exact published template version and application key are required.")));
        var applicationId = TemplateApplicationId.For(request.ProgramId, request.TemplateId, request.ApplicationKey);
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.TemplateId,
            request.ApplicationKey, applicationId, nameof(ApplyMethodologyTemplate), null,
            async (rules, actor, display, at, token) =>
            {
                var program = await operations.Sources.HydrateAsync(new ComplianceProgram(request.TenantId,
                    request.ProgramId), token).ConfigureAwait(false);
                if (!program.IsCreated)
                    return CommandFailure.MissingRecord("The client program was not found.");
                var version = await templates.VersionAsync(request.TemplateId, request.TemplateVersion, token)
                    .ConfigureAwait(false);
                if (version is null)
                    return CommandFailure.MissingRecord("The methodology-template version was not found.");
                if (version.Status != "published")
                    return CommandFailure.StateConflict("Only an approved published methodology-template version can be applied.");
                return rules.Apply(version, request.ApplicationKey, actor, display, at);
            }, ct);
    }
}
