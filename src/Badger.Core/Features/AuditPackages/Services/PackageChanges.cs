using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.AuditPackages.Services;

/// <summary>Event-specific deltas and pure rule error adaptation; no full parent snapshots are persisted.</summary>
static class PackageChanges
{
    public static Result<PreparedPackageDelta> Failure(CommandFailure failure) =>
        Result<PreparedPackageDelta>.Failure(failure.ToRequestError());
    public static Result<PreparedPackageDelta> Invalid(string message) =>
        Result<PreparedPackageDelta>.Failure(new RequestError(RequestErrorKind.Validation, message));
    public static Result<PreparedPackageDelta> Conflict(string message) =>
        Result<PreparedPackageDelta>.Failure(new RequestError(RequestErrorKind.Conflict, message));
    public static Uuid Member(OperationProvenance operation) =>
        Uuid.Parse(operation.Actor.Id, CultureInfo.InvariantCulture);
    public static AuditPackageContent Content(AuditPackageView view, AuditPackageVersionView version) =>
        new(view.ExaminationId, view.PackageKind, version.SourceSnapshotKind, version.SourceSnapshotId,
            version.SourceSnapshotSha256, view.Name, version.SelectedContent, version.SourcePeriodId);
    public static AuditPackageManifestVersionContent Version(AuditPackageView view,
        OperationProvenance operation)
    {
        var version = view.Versions[^1];
        return new AuditPackageManifestVersionContent(view.ProgramId, Content(view, version), version.Manifest,
            version.AmendsVersion, version.AmendmentReason, operation.Actor, operation.AcceptedAt);
    }
}
