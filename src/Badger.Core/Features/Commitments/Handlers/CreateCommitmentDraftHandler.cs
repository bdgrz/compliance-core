using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Commands;
using Badger.Features.Commitments.Models;
using Badger.Features.Programs.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Commitments.Handlers;

public sealed class CreateCommitmentDraftHandler(CommitmentOperations operations, ProviderSource providers)
    : IRequestHandler<CreateCommitmentDraft, CommitmentDraftRegistration>
{
    public ValueTask<Result<CommitmentDraftRegistration>> HandleAsync(IRequestContext<CreateCommitmentDraft> context, CancellationToken ct)
    {
        var request = context.Request;
        var kind = CommitmentDraft.NormalizeKind(request.Kind);
        var identifier = CommitmentDraft.NormalizeIdentifier(request.Identifier);
        if (request.DraftId == Uuid.Empty || request.DraftId != CommitmentDraft.IdFor(request.TenantId, request.ProgramId, kind, identifier))
            return ValueTask.FromResult(Result<CommitmentDraftRegistration>.Failure(new RequestError(RequestErrorKind.Validation,
                "DraftId must match the commitment kind and identifier.")));
        if (request.ProviderId == Uuid.Empty || kind == "subservice_responsibility" && request.ProviderId is null ||
            kind != "subservice_responsibility" && request.ProviderId is not null)
            return ValueTask.FromResult(Result<CommitmentDraftRegistration>.Failure(new RequestError(RequestErrorKind.Validation,
                "A CSOC requires a subservice provider; other commitment kinds cannot reference a provider.")));
        return operations.ExecuteAsync<CreateCommitmentDraft, CommitmentDraftRegistration>(context, request.TenantId, request.ProgramId,
            request.DraftId, request.DraftId, nameof(CreateCommitmentDraft), null,
            async (_, _, _, token) =>
            {
                if (request.ProviderId is { } providerId)
                {
                    var provider = await providers.GetAsync(request.TenantId, providerId, token).ConfigureAwait(false);
                    if (provider is null || !provider.Content.Subservice)
                        return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The subservice provider was not found in this tenant."));
                }
                var service = await operations.Sources.HydrateAsync(new ClientService(request.TenantId, request.ServiceId), token).ConfigureAwait(false);
                return service.IsActive && service.ProgramId == request.ProgramId ? Result.Success
                    : Result.Failure(new RequestError(RequestErrorKind.NotFound, "The program service was not found."));
            },
            (rules, actor, at) =>
            {
                var result = rules.Create(request.ProgramId, request.DraftId, request.ServiceId, kind, identifier, request.Statement,
                    request.Context, request.SourceReference, actor.MemberId, actor.Display, at, request.ProviderId);
                return result.IsSuccess ? Result.Success : Result.Failure(result.Error!);
            }, null, null, ct, authoredDigest: CommitmentCreateIntent.Digest(request));
    }
}
