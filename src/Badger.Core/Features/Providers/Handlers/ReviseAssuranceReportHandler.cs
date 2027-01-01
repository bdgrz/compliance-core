using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Providers.Handlers;

/// <summary>
///     Appends a revision at the expected revision of the report owner. The command id is the logical identity: an
///     exact retry replays the original result even after a later revision, and a changed actor, intent or expected
///     revision under the same id conflicts. A report held by a provider review refuses the revision until it settles.
/// </summary>
public sealed class ReviseAssuranceReportHandler(NativeOperationExecutor operations, IAggregateReader reader,
    AssuranceReferences references, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<ReviseAssuranceReport, AssuranceReportRegistration>
{
    const string CommandKind = nameof(ReviseAssuranceReport);
    const string Episode = "current";

    public async ValueTask<Result<AssuranceReportRegistration>> HandleAsync(
        IRequestContext<ReviseAssuranceReport> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.TenantId == Uuid.Empty || request.ProviderId == Uuid.Empty ||
            request.ReportId == Uuid.Empty || request.ExpectedRevision < 1)
            return Fail(RequestErrorKind.Validation,
                "An assurance report revision requires nonempty identities and the expected revision.");
        if (AssuranceRules.InputError(request.Content) is { } inputError)
            return Fail(RequestErrorKind.Validation, inputError);
        var normalized = AssuranceRules.Normalize(request.Content);
        if (AssuranceRules.Validate(normalized) is { } error)
            return Fail(RequestErrorKind.Validation, error);
        var actor = ProviderActor.From(context);
        var now = clock.GetUtcNow();
        var provenance = Owner(request).Provenance(request.CommandId, CommandKind, actor, Episode,
            (ulong)request.ExpectedRevision, AuthoredIntentDigest.Compute(request with { Content = normalized }), now);
        var binding = AcceptedOperationBinding.Of(provenance);
        var prior = await reader.HydrateAsync(Owner(request), ct).ConfigureAwait(false);
        FirstResponseDescriptor? response = null;
        ImmutableContentRef? contentRef = null;
        ImmutableContentRef? resultRef = null;
        var providerRevision = 0L;
        if (prior.Acceptance.Decide(binding) == NativeAcceptanceDecision.None)
        {
            var provider = await references.ProviderAsync(request.TenantId, request.ProviderId, ct)
                .ConfigureAwait(false);
            if (!provider.IsSuccess)
                return Result<AssuranceReportRegistration>.Failure(provider.Error);
            var prepared = prior.PrepareRevise(request.ExpectedRevision);
            if (!prepared.IsSuccess)
                return Result<AssuranceReportRegistration>.Failure(prepared.Error!);
            var artifact = await references.ArtifactAsync(request.TenantId, normalized.Citation, ct)
                .ConfigureAwait(false);
            if (!artifact.IsSuccess)
                return Result<AssuranceReportRegistration>.Failure(artifact.Error);
            providerRevision = provider.Value.Revision;
            contentRef = await ProviderAssuranceContent.WriteAsync(content, request.TenantId,
                ProviderAssuranceContent.ReportRevisedSchema, normalized, ct).ConfigureAwait(false);
            resultRef = await ProviderAssuranceContent.WriteAsync(content, request.TenantId,
                ProviderAssuranceContent.ReportRegistrationSchema,
                new AssuranceReportRegistration(request.ReportId, request.ExpectedRevision + 1), ct)
                .ConfigureAwait(false);
            response = ProviderAssuranceContent.Completed(resultRef, ProviderAssuranceContent.ReportRegistrationSchema);
        }
        var accepted = await operations.ExecuteAsync(new NativeOperation<ProviderAssuranceReport>(binding,
            () => Owner(request), owner => owner.Acceptance,
            owner =>
            {
                var checkedRevision = owner.PrepareRevise(request.ExpectedRevision);
                return checkedRevision.IsSuccess && response is not null
                    ? Result<FirstResponseDescriptor>.Success(response)
                    : Result<FirstResponseDescriptor>.Failure(checkedRevision.IsSuccess
                        ? AcceptedAppendResult.ConflictError
                        : checkedRevision.Error!);
            },
            (ProviderAssuranceReport owner, ImmutableContentRef frozen) => owner.Revise(provenance,
                request.ExpectedRevision, contentRef!, providerRevision, actor, now, frozen, resultRef!)),
            context, ct).ConfigureAwait(false);
        return await ProviderAssuranceContent.ReadFirstResponseAsync<AssuranceReportRegistration>(content,
            request.TenantId, ProviderAssuranceContent.ReportRegistrationSchema, accepted, ct).ConfigureAwait(false);
    }

    static ProviderAssuranceReport Owner(ReviseAssuranceReport request) =>
        new(request.TenantId, request.ProviderId, request.ReportId, request.CommandId);

    static Result<AssuranceReportRegistration> Fail(RequestErrorKind kind, string message) =>
        Result<AssuranceReportRegistration>.Failure(new RequestError(kind, message));
}
