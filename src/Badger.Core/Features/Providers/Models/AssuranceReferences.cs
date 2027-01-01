using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Commitments.Readers;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Providers.Readers;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Providers.Models;

/// <summary>Inspects the authoritative provider and governed artifacts an assurance record cites.</summary>
public sealed class AssuranceReferences(IAggregateReader reader, ProviderSource providers, IAssuranceReader assurance,
    AssuranceReadConsistency assuranceConsistency,
    CommitmentVersionReadConsistency commitmentConsistency, CommitmentReader commitments)
{
    public AssuranceReferences(IAggregateReader reader, ProviderSource providers)
        : this(reader, providers, null!, null!, null!, null!)
    {
    }

    public async ValueTask<Result<ProviderView>> ProviderAsync(Uuid tenantId, Uuid providerId, CancellationToken ct)
    {
        return await providers.GetAsync(tenantId, providerId, ct).ConfigureAwait(false) is { } provider &&
               provider.TenantId == tenantId
            ? Result<ProviderView>.Success(provider)
            : Result<ProviderView>.Failure(new RequestError(RequestErrorKind.NotFound, "The provider was not found."));
    }

    public async ValueTask<Result> ArtifactAsync(Uuid tenantId, ProviderSourceCitation? citation,
        CancellationToken ct) =>
        await ArtifactByIdAsync(tenantId, citation?.ArtifactId, ct).ConfigureAwait(false);

    public async ValueTask<Result> ArtifactByIdAsync(Uuid tenantId, Uuid? artifactId,
        CancellationToken ct)
    {
        if (artifactId is not { } id ||
            (await reader.HydrateAsync(new EvidenceArtifact(tenantId, id), ct).ConfigureAwait(false)).IsCreated)
            return Result.Success;
        return Result.Failure(new RequestError(RequestErrorKind.NotFound,
            "A governed artifact reference was not found in its owning context."));
    }

    public static RequestError? ServiceError(ProviderView provider, Uuid serviceId,
        Uuid? programId = null)
    {
        var declared = (provider.Content.Dependencies ?? []).Any(dependency =>
            dependency.SubjectKind == "client_service" && dependency.SubjectId == serviceId &&
            (programId is null || dependency.ProgramId == programId));
        return declared
            ? null
            : new RequestError(RequestErrorKind.Validation,
                "The provider does not declare the service named by this coverage gap.");
    }

    public async ValueTask<Result> CoverageGapSourceAsync(Uuid tenantId, ProviderView provider,
        Uuid serviceId, string sourceKind, Uuid sourceId, long sourceRevision,
        CancellationToken ct)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(assurance);
            ArgumentNullException.ThrowIfNull(assuranceConsistency);
            ArgumentNullException.ThrowIfNull(commitmentConsistency);
            if (ServiceError(provider, serviceId) is { } serviceError)
                return Result.Failure(serviceError);
            if (sourceRevision < 1 || sourceId == Uuid.Empty)
                return SourceNotFound();

            switch (sourceKind)
            {
                case "assurance_report":
                    {
                        var fence = await assuranceConsistency.CaptureFenceAsync(tenantId, ct)
                            .ConfigureAwait(false);
                        if (!fence.IsSuccess)
                            return Result.Failure(fence.Error);
                        var report = await assurance.GetReportRevisionAsync(tenantId, provider.ProviderId,
                            sourceId, sourceRevision, ct).ConfigureAwait(false);
                        var unchanged = await assuranceConsistency.ConfirmUnchangedAndCaughtUpAsync(
                            tenantId, fence.Value, ct).ConfigureAwait(false);
                        if (!unchanged.IsSuccess)
                            return unchanged;
                        return report is { } retained && retained.TenantId == tenantId &&
                               retained.ProviderId == provider.ProviderId
                            ? Result.Success
                            : SourceNotFound();
                    }
                case "provider_review":
                    {
                        if (sourceRevision != 1)
                            return SourceNotFound();
                        var fence = await assuranceConsistency.CaptureFenceAsync(tenantId, ct)
                            .ConfigureAwait(false);
                        if (!fence.IsSuccess)
                            return Result.Failure(fence.Error);
                        var review = await assurance.GetReviewAsync(tenantId, sourceId, ct).ConfigureAwait(false);
                        var unchanged = await assuranceConsistency.ConfirmUnchangedAndCaughtUpAsync(
                            tenantId, fence.Value, ct).ConfigureAwait(false);
                        if (!unchanged.IsSuccess)
                            return unchanged;
                        return review is { } retained && retained.TenantId == tenantId &&
                               retained.ProviderId == provider.ProviderId
                            ? Result.Success
                            : SourceNotFound();
                    }
                case "service_commitment" or "system_requirement" or "subservice_responsibility":
                    {
                        var draft = await commitments.ReadAsync(tenantId, sourceId, ct)
                            .ConfigureAwait(false);
                        if (!draft.IsCreated)
                            return SourceNotFound();
                        var version = await commitmentConsistency.GetAsync(tenantId, draft.ProgramId,
                            sourceId, sourceRevision, ct).ConfigureAwait(false);
                        return version.IsSuccess && version.Value.Kind == sourceKind &&
                               version.Value.ServiceId == serviceId &&
                               (sourceKind != "subservice_responsibility" ||
                                version.Value.ProviderId == provider.ProviderId)
                            ? Result.Success
                            : version.IsSuccess ? SourceNotFound() : Result.Failure(version.Error);
                    }
                case "evidence_artifact":
                    if (sourceRevision != 1)
                        return SourceNotFound();
                    var artifact = await reader.HydrateAsync(new EvidenceArtifact(tenantId, sourceId), ct)
                        .ConfigureAwait(false);
                    if (!artifact.IsCreated)
                        return SourceNotFound();
                    return artifact.State == EvidenceArtifactStates.Available
                        ? Result.Success
                        : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The provider coverage evidence artifact is not available for use."));
                default:
                    return SourceNotFound();
            }
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result.Failure(CommitmentReadFailure.Of(failure));
        }
    }

    static Result SourceNotFound() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The provider coverage source was not found in its owning context."));
}
