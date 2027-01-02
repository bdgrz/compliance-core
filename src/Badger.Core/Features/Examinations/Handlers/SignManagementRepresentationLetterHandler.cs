using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Handlers;

public sealed class SignManagementRepresentationLetterHandler(IAggregateExecutor executor,
    IAggregateReader reader, TimeProvider clock) : IRequestHandler<SignManagementRepresentationLetter>
{
    public async ValueTask<Result> HandleAsync(
        IRequestContext<SignManagementRepresentationLetter> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!ExaminationCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out _))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "A representation-letter signature requires a personal HTTP actor."));
        if (request.SignerMemberId != actorMemberId)
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "A representation letter can only be signed by the authenticated named signer."));
        if (request.SignedAt == default || request.SignedAt > clock.GetUtcNow())
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A representation-letter signature requires a non-future signing time."));

        var letter = await reader.HydrateAsync(new ManagementRepresentationLetter(request.TenantId,
            request.ProgramId, request.LetterId), ct).ConfigureAwait(false);
        if (letter.Current is not { } current || current.ProgramId != request.ProgramId)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The management representation letter was not found."));
        // A retained signature answers its retry even when the artifact is no longer available.
        if (current.Signatures.FirstOrDefault(item => item.SignerMemberId == actorMemberId) is { } signed)
            return signed.SignedArtifactId == request.SignedArtifactId && signed.SignedAt == request.SignedAt
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "A signer's retained letter artifact is immutable."));

        var artifact = await reader.HydrateAsync(new EvidenceArtifact(request.TenantId,
            request.SignedArtifactId), ct).ConfigureAwait(false);
        if (!artifact.IsCreated)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The signed letter artifact was not found."));
        if (artifact.State != EvidenceArtifactStates.Available || artifact.ContentSha256 is not { } sha256)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A representation letter can retain only an available inspected signed artifact."));

        return await executor.ExecuteAsync(new ManagementRepresentationLetter(request.TenantId,
                request.ProgramId, request.LetterId), aggregate =>
                CommandFailureRequestAdapter.ToOutcome(aggregate.Sign(aggregate.Revision,
                    actorMemberId, request.SignedArtifactId, sha256, request.SignedAt)), context, ct)
            .ConfigureAwait(false);
    }
}
