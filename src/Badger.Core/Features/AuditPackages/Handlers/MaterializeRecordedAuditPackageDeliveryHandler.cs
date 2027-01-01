using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.History;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPackages.Services;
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
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Commands;
using Badger.Features.AuditPackages.Events;
using Badger.Features.AuditPackages.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AuditPackages.Handlers;

/// <summary>Materializes the exact admitted personal handoff even after a later manifest version exists.</summary>
public sealed class MaterializeRecordedAuditPackageDeliveryHandler(AuditPackageSourceVerifier verifier,
    IAggregateReader reader, ReceiverAppend append, IImmutableContentStore content, TimeProvider clock, IDomainEventReader events)
    : IRequestHandler<MaterializeRecordedAuditPackageDelivery, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<MaterializeRecordedAuditPackageDelivery> context, CancellationToken ct)
    {
        var command = context.Request;
        if (command.CommandId == Uuid.Empty || command.ExpectedRevision is not (null or 0) ||
            !Uuid.TryParse(command.Target.Realm, CultureInfo.InvariantCulture, out var tenant) ||
            command.Generation != command.ManifestVersion || command.Target != new AuditPackageDelivery(tenant,
                command.PackageId, command.ManifestVersion, command.DeliveryId).Stream)
            return ReceiverAppend.Invalid("The historical handoff names another child, generation or revision.");
        try
        {
            var verified = await verifier.DeliveryAsync(tenant, command.PackageId, command.DeliveryId,
                command.ManifestVersion, command.OperationId, command.Source, command.Intent, ct).ConfigureAwait(false);
            if (!verified.IsSuccess)
                return Result<ReceiverOutcome>.Failure(verified.Error!);
            if (command.CommandId != EffectIdentity.CommandId(command.Source.EventId,
                    $"{AuditPackageDeliveryRecordingProcess.Name}:{nameof(MaterializeRecordedAuditPackageDelivery)}", command.Target.ToString(), verified.Value!.Header.Episode))
                return ReceiverAppend.Invalid("The receiver command id differs from its exact source effect key.");
            var parent = await reader.HydrateAsync(new AuditPackageManifest(tenant, command.PackageId), ct)
                .ConfigureAwait(false);
            var history = await AuditPackageManifestHistory.ReadAsync(events, parent, ct).ConfigureAwait(false);
            var admitted = (AuditPackageDeliveryAdmitted)history.FactById(command.Source.EventId)!;
            var operation = SourceUseReceiverSupport.Child(command.CommandId, nameof(MaterializeRecordedAuditPackageDelivery),
                command.Source.EventId, verified.Value!.Header, command.Target, clock.GetUtcNow());
            var terminalResult = await PackageContent.FreezeUnitResultAsync(content, tenant, ct).ConfigureAwait(false);
            return await append.ApplyAsync(() => new AuditPackageDelivery(tenant, command.PackageId,
                    command.ManifestVersion, command.DeliveryId, command.CommandId), owner => owner.Acceptance,
                AcceptedOperationBinding.Of(operation), owner => owner.IsMaterialized
                    ? ReceiverAppend.Invalid("The handoff child was materialized by another logical effect.") : default(Result<ReceiverOutcome>?),
                owner => owner.Materialize(admitted.ProgramId, operation, verified.Value!, command.Intent,
                    command.Source, terminalResult), context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return ReceiverAppend.Wait("The admitted handoff content is not available yet: " + exception.Message);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return ReceiverAppend.Invalid("The admitted handoff content cannot be verified: " + exception.Message);
        }
    }
}
