using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AuditPackages.Commands;
using Badger.Features.AuditPackages.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.AuditPackages.Handlers;

/// <summary>Admits one complete next-version manifest; exact retries bypass later source changes.</summary>
public sealed class AmendAuditPackageHandler(AuditPackageRootOperation operations, AuditPackageSourceBuilder sources,
    IImmutableContentStore content) : IRequestHandler<AmendAuditPackage>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<AmendAuditPackage> context, CancellationToken ct)
    {
        var request = context.Request;
        var outcome = await operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.PackageId,
            request.CommandId, nameof(AmendAuditPackage), request.ExpectedRevision, owner => owner.CurrentVersion + 1,
            owner => owner.PrepareWrite(request.ProgramId, request.ExpectedRevision, owner.CurrentVersion,
                allowFrozen: true), async (snapshot, operation, token) =>
            {
                var view = snapshot.View!;
                var prior = view.Versions[^1];
                if ((request.Content is null) == (request.IncludedRecordIds is null))
                    return PackageChanges.Invalid("An amendment requires exactly one complete or retained selection.");
                AuditPackageContent selected;
                if (request.Content is { } complete)
                {
                    if (complete.ExaminationId != view.ExaminationId || complete.PackageKind != view.PackageKind ||
                        complete.Name != view.Name || complete.SourcePeriodId != prior.SourcePeriodId ||
                        complete.SourceSnapshotKind != prior.SourceSnapshotKind)
                        return PackageChanges.Conflict("An amendment must preserve package identity and source kind/period.");
                    selected = complete;
                }
                else
                {
                    var ids = request.IncludedRecordIds!;
                    if (ids.Count == 0 || ids.Any(id => id == Uuid.Empty) || ids.Distinct().Count() != ids.Count)
                        return PackageChanges.Invalid("An amendment requires unique nonempty selected identities.");
                    var retained = prior.SelectedContent.Where(item => ids.Contains(item.SourceRecordId)).ToArray();
                    if (retained.Select(item => item.SourceRecordId).Distinct().Count() != ids.Count)
                        return PackageChanges.Conflict("An amendment may retain only records in its exact prior selection.");
                    selected = PackageChanges.Content(view, prior) with { SelectedContent = retained };
                }
                var resolved = await sources.ResolveAsync(request.TenantId, request.ProgramId, selected, token)
                    .ConfigureAwait(false);
                if (!resolved.IsSuccess)
                    return Result<PreparedPackageDelta>.Failure(resolved.Error!);
                var rules = new AuditPackageRules(request.TenantId, request.ProgramId, request.PackageId, view);
                if (rules.Amend(request.ExpectedRevision, request.AmendmentReason, resolved.Value!.SourceSnapshotId,
                        resolved.Value.SourceSnapshotSha256, resolved.Value.SelectedContent, PackageChanges.Member(operation),
                        operation.Actor.Display, operation.AcceptedAt) is { } failure)
                    return PackageChanges.Failure(failure);
                return Result<PreparedPackageDelta>.Success(await PackageContent.DeltaAsync(content, request.TenantId,
                    "AuditPackageAmended.change.v1", PackageChanges.Version(rules.Current!, operation), token)
                    .ConfigureAwait(false));
            }, (owner, operation, delta, response, result) => owner.Amend(request.ProgramId,
                request.ExpectedRevision, operation, delta.Content, response, result), false, ct).ConfigureAwait(false);
        return AuditPackageRootOperation.Unit(outcome);
    }
}
