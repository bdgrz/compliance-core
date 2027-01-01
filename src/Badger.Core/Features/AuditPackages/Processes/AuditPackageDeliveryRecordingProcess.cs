using System.Globalization;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Commands;
using Badger.Features.AuditPackages.Events;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Processes.Models;
namespace Badger.Features.AuditPackages.Processes;

/// <summary>Independent historical delivery materialization with no external send or abort stage.</summary>
public static class AuditPackageDeliveryRecordingProcess
{
    public const string Name = "AuditPackageDeliveryRecordingProcess";
    public static ProcessDefinition Definition() => new(Name, [nameof(AuditPackageDeliveryAdmitted)], false,
        [new ProcessStageDefinition("materialize", [nameof(MaterializeRecordedAuditPackageDelivery)], PerTarget: true)],
        [], CreateAsync);

    static async ValueTask<IRequest<ReceiverOutcome>?> CreateAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        if (step.Receiver != nameof(MaterializeRecordedAuditPackageDelivery))
            return null;
        var tenant = Uuid.Parse(step.Record.Key.Realm, CultureInfo.InvariantCulture);
        var intent = await PackageContent.ReadAsync<PackageDeliveryRecordingIntent>(
            services.GetRequiredService<IImmutableContentStore>(), tenant, step.Record.Intent, ct).ConfigureAwait(false);
        var target = new AuditPackageDelivery(tenant, intent.PackageId, intent.PackageVersion, intent.DeliveryId).Stream;
        if (step.Target != target.ToString())
            throw new ImmutableContentIntegrityException("The delivery process target differs from its canonical child.");
        return new MaterializeRecordedAuditPackageDelivery(step.CommandId, step.Record.Source,
            new AuditPackageDelivery(tenant, intent.PackageId, intent.PackageVersion, intent.DeliveryId).Stream,
            step.Record.Key.RootOperationId, intent.PackageVersion, null, step.Record.Intent,
            intent.PackageId, intent.DeliveryId, intent.PackageVersion);
    }
}
