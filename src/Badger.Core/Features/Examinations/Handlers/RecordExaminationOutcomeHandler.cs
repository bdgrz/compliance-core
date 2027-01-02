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
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.AuditPackages.Readers;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
using Badger.Features.Examinations.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.Handlers;

/// <summary>Records the external auditor's result against its exact delivered package and report.</summary>
public sealed class RecordExaminationOutcomeHandler(IAggregateExecutor executor,
    IAggregateReader reader, AuditPackageReader packages, TimeProvider clock) : IRequestHandler<RecordExaminationOutcome>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<RecordExaminationOutcome> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!ExaminationCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out var actorDisplay))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Recording an examination outcome requires a personal HTTP actor."));
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.ExaminationId == Uuid.Empty || request.OutcomeId == Uuid.Empty ||
            request.PackageId == Uuid.Empty || request.PackageVersion < 1 ||
            request.ReportArtifactId == Uuid.Empty)
            return Invalid("An examination outcome requires exact examination, package, version, and outcome identities.");

        // A recorded outcome answers its retry before any package or artifact state that may have moved on.
        var existing = await reader.HydrateAsync(new AuditOutcome(request.TenantId, request.ProgramId,
            request.OutcomeId), ct).ConfigureAwait(false);
        if (existing.Current is { } recorded)
            return recorded.ProgramId == request.ProgramId && recorded.RecordedByMemberId == actorMemberId &&
                   SameRequest(recorded.Content, request)
                ? Result.Success
                : Conflict("An audit outcome is immutable once recorded.");

        var package = await ExaminationSignOffSourceValidator.ReadPackageAsync(packages, request.TenantId,
            request.ProgramId, request.PackageId, ct)
            .ConfigureAwait(false);
        if (!package.IsSuccess)
            return Result.Failure(package.Error!);
        if (package.Value.View is not { } packageView)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The audit package was not found in this program."));
        if (packageView.ExaminationId != request.ExaminationId)
            return Conflict("The audit package belongs to a different examination.");

        var version = packageView.Versions.SingleOrDefault(item =>
            item.PackageVersion == request.PackageVersion);
        if (version is null)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The audit package version was not found."));
        var manifest = version.Manifest;
        var delivery = version.Deliveries.FirstOrDefault(delivery =>
                delivery.Status == "delivered" && delivery.PackageVersion == version.PackageVersion &&
                delivery.ManifestId == manifest.AuditPackageManifestId &&
                StringComparer.OrdinalIgnoreCase.Equals(delivery.ManifestSha256, manifest.ManifestSha256));
        if (version.Status != "delivered" || delivery is null)
            return Conflict("An auditor outcome must bind to a package version that was delivered.");
        if (request.IssuedOn == default ||
            request.IssuedOn < DateOnly.FromDateTime(delivery.UpdatedAt.UtcDateTime))
            return Conflict("The auditor report date cannot precede delivery of its exact package version.");
        var expectedSourceKind = packageView.PackageKind switch
        {
            "type_i" => "type_i_baseline",
            "type_ii" => "type_ii_close_snapshot",
            _ => null,
        };
        if (manifest.AuditPackageId != packageView.AuditPackageId ||
            manifest.PackageVersion != version.PackageVersion ||
            manifest.SourceSnapshotId != version.SourceSnapshotId ||
            !StringComparer.OrdinalIgnoreCase.Equals(manifest.SourceSnapshotSha256,
                version.SourceSnapshotSha256) ||
            expectedSourceKind is null || version.SourceSnapshotKind != expectedSourceKind)
            return Conflict("The delivered package version has inconsistent frozen source or manifest identity.");

        string? reportArtifactSha256 = null;
        if (request.ReportArtifactId is { } reportArtifactId)
        {
            var artifact = await reader.HydrateAsync(new EvidenceArtifact(request.TenantId,
                reportArtifactId), ct).ConfigureAwait(false);
            if (!artifact.IsCreated)
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The issued auditor report artifact was not found."));
            if (artifact.State != EvidenceArtifactStates.Available ||
                artifact.ContentSha256 is not { } availableReportHash)
                return Conflict("The auditor report artifact must be available after inspection.");
            reportArtifactSha256 = availableReportHash;
        }

        var recordedAt = clock.GetUtcNow();
        if (recordedAt == default || request.IssuedOn > DateOnly.FromDateTime(recordedAt.UtcDateTime))
            return Invalid("The auditor report date must be present and cannot be in the future.");

        var content = new AuditOutcomeContent(request.ExaminationId, packageView.PackageKind,
            version.SourceSnapshotId, version.SourceSnapshotSha256, packageView.AuditPackageId,
            version.PackageVersion, manifest.AuditPackageManifestId, manifest.ManifestSha256,
            "auditor", request.OutcomeCode, request.OutcomeSummary, request.IssuedReportReference,
            request.ReportArtifactId, reportArtifactSha256, request.IssuedOn);
        return await executor.ExecuteAsync(new AuditOutcome(request.TenantId, request.ProgramId,
                request.OutcomeId), outcome => CommandFailureRequestAdapter.ToOutcome(
                outcome.Record(content, actorMemberId, actorDisplay, recordedAt)), context, ct)
            .ConfigureAwait(false);
    }

    static bool SameRequest(AuditOutcomeContent recorded, RecordExaminationOutcome request) =>
        recorded.ExaminationId == request.ExaminationId && recorded.PackageId == request.PackageId &&
        recorded.PackageVersion == request.PackageVersion &&
        recorded.OutcomeCode == request.OutcomeCode?.Trim().ToLowerInvariant() &&
        recorded.OutcomeSummary == request.OutcomeSummary &&
        recorded.ReportReference == request.IssuedReportReference?.Trim() &&
        recorded.ReportArtifactId == request.ReportArtifactId && recorded.IssuedOn == request.IssuedOn;

    static Result Invalid(string message) =>
        Result.Failure(new RequestError(RequestErrorKind.Validation, message));

    static Result Conflict(string message) =>
        Result.Failure(new RequestError(RequestErrorKind.Conflict, message));
}
