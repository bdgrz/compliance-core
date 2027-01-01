using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Rules;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Execution;
namespace Badger.Features.Risks.Handlers;

/// <summary>Resolves an exact accepted publication before checking mutable program or version state.</summary>
public sealed class PublishRiskMethodVersionHandler(NativeOperationExecutor operations,
    IAggregateReader reader, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<PublishRiskMethodVersion, PortiaCreateOutcome<RiskMethodVersionView>>
{
    public async ValueTask<Result<PortiaCreateOutcome<RiskMethodVersionView>>> HandleAsync(
        IRequestContext<PublishRiskMethodVersion> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty || request.ExpectedVersion < 0)
            return Result<PortiaCreateOutcome<RiskMethodVersionView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "A method publication requires its tenant, program and original non-negative version."));
        var actor = RiskActor.From(context.Actor, request.TenantId);
        var command = ((IIdentifiedRequest)request).RequestId;
        var stream = new RiskMethod(request.TenantId, request.ProgramId).Stream;
        var provenance = RootOperation.Provenance(command, nameof(PublishRiskMethodVersion), stream,
            ActorReference.ForMember(actor.MemberId, actor.Display), request.ExpectedVersion,
            AuthoredIntentDigest.Compute(request), clock.GetUtcNow()) with
        { FirstOwner = stream };
        ImmutableContentRef? body = null;
        ImmutableContentRef? result = null;
        try
        {
            var accepted = await operations.ExecuteAsync(new NativeOperation<RiskMethod>(AcceptedOperationBinding.Of(provenance),
                () => new RiskMethod(request.TenantId, request.ProgramId, command), owner => owner.Acceptance,
                async (owner, token) =>
                {
                    var gate = owner.PreparePublish(request.ExpectedVersion);
                    if (!gate.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(gate.Error!);
                    var program = await reader.HydrateAsync(new ComplianceProgram(request.TenantId, request.ProgramId), token).ConfigureAwait(false);
                    if (!program.IsCreated)
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound, "The program was not found."));
                    var rules = new RiskMethodRules(request.TenantId, request.ProgramId);
                    var validation = rules.Publish(request.ProgramId, 0, request.LikelihoodScale, request.ImpactScale,
                        request.AppetiteThreshold, provenance.Actor, provenance.AcceptedAt);
                    if (validation is not null)
                        return Result<FirstResponseDescriptor>.Failure(validation.ToRequestError());
                    var version = rules.Current! with
                    {
                        Version = request.ExpectedVersion + 1,
                        MethodVersionId = Uuid.CreateVersion5(owner.Id,
                            (request.ExpectedVersion + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    };
                    body = await NativeContent.WriteAsync(content, request.TenantId, RiskMethodContent.Schema, new RiskMethodPublicationContent(request, version), token).ConfigureAwait(false);
                    var frozen = await NativeContent.FreezeAsync(content, request.TenantId, RiskMethodContent.ResultSchema, version, token).ConfigureAwait(false);
                    result = frozen.Result;
                    return Result<FirstResponseDescriptor>.Success(frozen.Response);
                }, (owner, first) => owner.Append(provenance, body!, first, result!)), context, ct).ConfigureAwait(false);
            var response = await NativeContent.ResponseAsync<RiskMethodVersionView>(content, request.TenantId,
                accepted, ct).ConfigureAwait(false);
            return PortiaCreateOutcomes.From(response,
                accepted.IsSuccess && accepted.Value is AcceptedAppendResult.Committed);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<PortiaCreateOutcome<RiskMethodVersionView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact risk method content cannot be verified.", error is ImmutableContentUnavailableException));
        }
    }
}
