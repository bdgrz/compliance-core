using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Contracts;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AuditPackages.Commands;
using Badger.Features.AuditPackages.Events;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AuditPackages.Handlers;

/// <summary>Validates the exact source selection and actual stored archive; proof absence never passes validation.</summary>
public sealed class ValidateAuditPackageHandler(AuditPackageRootOperation operations, AuditPackageSourceBuilder sources,
    IArtifactContentStore artifacts, IImmutableContentStore content) : IRequestHandler<ValidateAuditPackage>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ValidateAuditPackage> context, CancellationToken ct)
    {
        var request = context.Request;
        var outcome = await operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.PackageId,
            request.CommandId, nameof(ValidateAuditPackage), request.ExpectedRevision, _ => request.PackageVersion,
            owner => owner.PrepareWrite(request.ProgramId, request.ExpectedRevision, request.PackageVersion),
            async (snapshot, operation, token) =>
            {
                if (string.IsNullOrWhiteSpace(request.ValidationKey))
                    return PackageChanges.Invalid("Validation requires a nonempty stable key.");
                var view = snapshot.View!;
                var version = view.Versions[^1];
                if (version.Validations.Any(item => item.ValidationKey == request.ValidationKey.Trim()))
                    return PackageChanges.Conflict("The validation key already exists; replay its original command id.");
                var resolved = await sources.ResolveAsync(request.TenantId, request.ProgramId,
                    PackageChanges.Content(view, version), token).ConfigureAwait(false);
                // A validation fact is permanent, so a source or archive that cannot be read now is retried, not recorded.
                if (resolved.Error is { IsTransient: true } unreadable)
                    return Result<PreparedPackageDelta>.Failure(unreadable);
                var failureCode = resolved.IsSuccess ? null : "frozen_source_mismatch";
                if (failureCode is null)
                {
                    if (version.BuildAttempts.LastOrDefault(attempt => attempt.Status == "built") is not { } build)
                        return PackageChanges.Conflict("Build the package archive before validating it.");
                    failureCode = await AuditPackageArchiveVerifier.FailureCodeAsync(artifacts, request.TenantId, build,
                        version.Manifest, token).ConfigureAwait(false);
                    if (failureCode == "archive_content_unavailable")
                        return Result<PreparedPackageDelta>.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The package archive cannot be read now; retry the validation.", true));
                }
                AuditPackageValidationFinding[] findings = failureCode is null ? [] :
                    [new AuditPackageValidationFinding(Uuid.CreateVersion5(request.PackageId,
                        $"{request.PackageVersion}\n{request.ValidationKey}\n{failureCode}"), failureCode, "error", true,
                        false, "The exact frozen source or actual archive did not verify: " + failureCode)];
                var rules = new AuditPackageRules(request.TenantId, request.ProgramId, request.PackageId, view);
                if (rules.RecordValidation(request.ExpectedRevision, checked((int)request.PackageVersion),
                        request.ValidationKey, findings, PackageChanges.Member(operation), operation.Actor.Display,
                        operation.AcceptedAt) is { } failure)
                    return PackageChanges.Failure(failure);
                var validation = rules.Current!.Versions[^1].Validations.Last(item =>
                    item.ValidationKey == request.ValidationKey.Trim());
                return Result<PreparedPackageDelta>.Success(await PackageContent.DeltaAsync(content, request.TenantId,
                    "AuditPackageValidated.change.v1", validation, token).ConfigureAwait(false));
            }, (owner, operation, delta, response, result) => owner.RecordValidation(request.ProgramId,
                request.ExpectedRevision, request.PackageVersion, operation, delta.Content, response, result), false, ct)
            .ConfigureAwait(false);
        return AuditPackageRootOperation.Unit(outcome);
    }
}
