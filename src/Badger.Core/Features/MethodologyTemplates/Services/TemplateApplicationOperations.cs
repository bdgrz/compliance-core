using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.MethodologyTemplates.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Services;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.Content.Persistence;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.MethodologyTemplates.Services;

/// <summary>Resolves exact native retries before source reads, then freezes one business delta and original result under owner OCC.</summary>
public sealed class TemplateApplicationOperations(IAggregateReader reader, TemplateApplicationReader applications,
    NativeOperationExecutor operations, IImmutableContentStore content, TimeProvider clock)
{
    public IAggregateReader Sources => reader;

    public async ValueTask<Result> ExecuteAsync<T>(IRequestContext<T> context, Uuid tenant, Uuid program,
        Uuid template, string applicationKey, Uuid commandId, string kind, long? expectedRevision,
        Func<TemplateApplicationRules, Uuid, string, DateTimeOffset, CancellationToken, ValueTask<CommandFailure?>> prepare,
        CancellationToken ct) where T : IRequestBase
    {
        if (tenant == Uuid.Empty || program == Uuid.Empty || template == Uuid.Empty || commandId == Uuid.Empty ||
            string.IsNullOrWhiteSpace(applicationKey) || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A template application requires exact scoped identities and an authorized personal actor."));
        var actor = ClientServiceActor.Snapshot(context);
        var applicationId = TemplateApplicationId.For(program, template, applicationKey);
        var operation = OwnerProvenance.For(new TemplateApplication(tenant, program, applicationId), commandId, kind,
            ActorReference.ForMember(actor.MemberId, actor.Display), applicationId.ToString(),
            expectedRevision is { } expected ? unchecked((ulong)expected) : null,
            IntentDigest(context.Request), clock.GetUtcNow());
        try
        {
            long revision = 0;
            ulong physical = 0;
            TemplateApplicationView? before = null;
            TemplateApplicationView? after = null;
            TemplateApplicationHeader? header = null;
            TemplateApplicationMutationContent? mutation = null;
            ImmutableContentRef? change = null;
            ImmutableContentRef? outcome = null;
            var accepted = await operations.ExecuteAsync(new NativeOperation<TemplateApplication>(
                AcceptedOperationBinding.Of(operation), () => new TemplateApplication(tenant, program, applicationId, commandId),
                owner => owner.Acceptance,
                async (owner, token) =>
                {
                    if (owner.Header is { } existing && existing.ProgramId != program)
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound,
                            "The template application was not found."));
                    if (expectedRevision is { } expected && expected != owner.Revision)
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The template application revision is stale."));
                    var snapshot = await applications.ReadAsync(owner, tenant, program, token).ConfigureAwait(false);
                    before = snapshot.View;
                    var rules = new TemplateApplicationRules(tenant, program, applicationId, before);
                    if (await prepare(rules, actor.MemberId, actor.Display, operation.AcceptedAt, token).ConfigureAwait(false) is { } failure)
                        return Result<FirstResponseDescriptor>.Failure(failure.ToRequestError());
                    if (rules.PendingChanges.Count != 1)
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                            "A new logical application operation must establish one new business fact."));
                    mutation = rules.PendingChanges[0];
                    after = rules.Current!;
                    header = rules.Header();
                    change = await content.WriteJsonAsync(tenant.ToString(), Uuid.CreateVersion4(),
                        TemplateApplicationReader.Schema, mutation, token).ConfigureAwait(false);
                    var response = await UnitResponses.FreezeAsync(content, tenant.ToString(), token).ConfigureAwait(false);
                    outcome = await content.WriteJsonAsync(tenant.ToString(), Uuid.CreateVersion4(),
                        "mutation-result-content.v1", new MutationResultContent(response.ResultSchema, response.Body), token)
                        .ConfigureAwait(false);
                    revision = owner.Revision;
                    physical = owner.CommittedStreamPosition;
                    return Result<FirstResponseDescriptor>.Success(response);
                }, (owner, first) => owner.Append(Fact(kind, header!, change!, operation, first, outcome!), revision,
                    physical, mutation!, before, after!)), context, ct).ConfigureAwait(false);
            if (accepted.IsSuccess && accepted.Value is AcceptedAppendResult.Committed or AcceptedAppendResult.Replayed)
            {
                var descriptor = accepted.Value switch
                {
                    AcceptedAppendResult.Committed committed => committed.Response,
                    AcceptedAppendResult.Replayed replayed => replayed.Response,
                    _ => throw new ImmutableContentIntegrityException("The application has another original outcome."),
                };
                if (descriptor.HttpStatus != 200 || descriptor.ResultSchema != UnitResult.Schema ||
                    descriptor.Body is not StandardResponseBody body || body.Content.Schema != UnitResult.Schema)
                    throw new ImmutableContentIntegrityException("The application has another original result schema.");
                _ = await content.ReadJsonAsync<UnitResult>(tenant.ToString(), body.Content, ct).ConfigureAwait(false);
            }
            return UnitResponses.ToResult(accepted);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The template application's immutable content cannot be verified.",
                isTransient: exception is ImmutableContentUnavailableException));
        }
    }

    static string IntentDigest<T>(T request) where T : IRequestBase => request switch
    {
        ApplyMethodologyTemplate value => AuthoredIntentDigest.Compute(value with { ApplicationKey = value.ApplicationKey.Trim() }),
        ProposeTemplateSuccessorAdoption value => AuthoredIntentDigest.Compute(value with
        {
            ApplicationKey = value.ApplicationKey.Trim(),
            Disposition = (value.Disposition?.Trim() ?? string.Empty).ToLowerInvariant(),
        }),
        RecordTemplateSuccessorDisposition value => AuthoredIntentDigest.Compute(value with
        {
            ApplicationKey = value.ApplicationKey.Trim(),
            Disposition = (value.Disposition?.Trim() ?? string.Empty).ToLowerInvariant(),
            Rationale = value.Rationale?.Trim() ?? string.Empty,
        }),
        _ => throw new InvalidOperationException("The application has another authored command."),
    };

    static DomainEvent Fact(string kind, TemplateApplicationHeader header, ImmutableContentRef content,
        OperationProvenance operation, ImmutableContentRef first, ImmutableContentRef result) => kind switch
        {
            nameof(ApplyMethodologyTemplate) => new MethodologyTemplateApplied(header.TenantId, header.TemplateApplicationId,
                header.Revision, header.ActorMemberId, header, content, header.UpdatedAt, operation, first, result),
            nameof(ProposeTemplateSuccessorAdoption) => new TemplateSuccessorAdoptionProposed(header.TenantId,
                header.TemplateApplicationId, header.Revision, header.ActorMemberId, header, content, header.UpdatedAt,
                operation, first, result),
            nameof(RecordTemplateSuccessorDisposition) => new TemplateSuccessorDispositionRecorded(header.TenantId,
                header.TemplateApplicationId, header.Revision, header.ActorMemberId, header, content, header.UpdatedAt,
                operation, first, result),
            _ => throw new InvalidOperationException("The application has another selected native command."),
        };
}
