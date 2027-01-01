using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Contracts;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Commands;
using Badger.Features.AuditPackages.Processes;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AuditPackages.Handlers;

/// <summary>Creates verified archive bytes and durably publishes successful output before acknowledging start.</summary>
public sealed class StartAuditPackageBuildHandler(AuditPackageSourceVerifier verifier,
    AuditPackageArchiveBuilder builder, IAuditPackageBuildOutputs outputs, IImmutableContentStore content)
    : IRequestHandler<StartAuditPackageBuild, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<StartAuditPackageBuild> context,
        CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.ExpectedRevision is not null ||
            !Uuid.TryParse(command.Target.Realm, CultureInfo.InvariantCulture, out var tenant) ||
            command.Target != new AuditPackageManifest(tenant, command.PackageId).Stream ||
            command.Generation != command.ManifestVersion)
            return ReceiverAppend.Invalid("The build effect names another owner, generation or revision authority.");
        try
        {
            var verified = await verifier.BuildAsync(tenant, command.PackageId, command.BuildId, command.ManifestVersion,
                command.OperationId, command.Source, command.Intent, ct).ConfigureAwait(false);
            if (!verified.IsSuccess)
                return Result<ReceiverOutcome>.Failure(verified.Error!);
            if (command.CommandId != EffectIdentity.CommandId(command.Source.EventId,
                    $"{AuditPackageBuildProcess.Name}:{nameof(StartAuditPackageBuild)}", command.Target.ToString(), verified.Value!.Intent.Header.Episode))
                return ReceiverAppend.Invalid("The receiver command id differs from its exact source effect key.");
            var existing = await outputs.ReadAsync(tenant, command.BuildId, ct).ConfigureAwait(false);
            if (existing is not null)
                return existing.Source == command.Source && existing.Intent == command.Intent
                    ? Result<ReceiverOutcome>.Success(new ReceiverOutcome.Performed("verified_archive_recorded"))
                    : ReceiverAppend.Invalid("The logical build output belongs to another exact source or intent.");
            if (verified.Value!.Owner.IsFrozen(command.ManifestVersion))
                return ReceiverAppend.Superseded("The admitted build version was already frozen by a delivery.");
            var built = await builder.BuildAsync(tenant, verified.Value.Manifest, ct).ConfigureAwait(false);
            if (!built.IsSuccess)
                return Result<ReceiverOutcome>.Failure(built.Error!);
            var frozen = await content.WriteJsonAsync(tenant.ToString(),
                Uuid.CreateVersion5(command.BuildId, "verified-output:" + command.Source.EventId),
                "audit-package-build-output.v1", built.Value!, ct).ConfigureAwait(false);
            await outputs.PublishIfAbsentAsync(new AuditPackageBuildOutputRecord(tenant, command.BuildId,
                command.Source, command.Intent, frozen), ct).ConfigureAwait(false);
            return Result<ReceiverOutcome>.Success(new ReceiverOutcome.Performed("verified_archive_recorded"));
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return ReceiverAppend.Wait("The admitted build content is not available yet: " + exception.Message);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return ReceiverAppend.Invalid("The admitted build content cannot be verified: " + exception.Message);
        }
    }
}
