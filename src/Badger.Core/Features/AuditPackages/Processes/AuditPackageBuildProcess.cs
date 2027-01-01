using System.Globalization;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Commands;
using Badger.Features.AuditPackages.Events;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.AuditPackages.Processes;

/// <summary>Technical ordered build stages; retries and failures never become manifest business facts.</summary>
public static class AuditPackageBuildProcess
{
    public const string Name = "AuditPackageBuildProcess";
    public static ProcessDefinition Definition() => new(Name, [nameof(AuditPackageBuildRequested)], true,
        [new ProcessStageDefinition("start", [nameof(StartAuditPackageBuild)], PerTarget: true),
            new ProcessStageDefinition("record", [nameof(RecordAuditPackageBuildResult)], PerTarget: true)], [],
        CreateAsync);

    static async ValueTask<IRequest<ReceiverOutcome>?> CreateAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var tenant = Uuid.Parse(step.Record.Key.Realm, CultureInfo.InvariantCulture);
        var content = services.GetRequiredService<IImmutableContentStore>();
        var intent = await PackageContent.ReadAsync<PackageBuildIntent>(content, tenant, step.Record.Intent, ct)
            .ConfigureAwait(false);
        var target = new AuditPackageManifest(tenant, intent.PackageId).Stream;
        if (step.Target != target.ToString())
            throw new ImmutableContentIntegrityException("The build process target differs from its canonical owner.");
        if (step.Receiver == nameof(StartAuditPackageBuild))
            return new StartAuditPackageBuild(step.CommandId, step.Record.Source, target,
                step.Record.Key.RootOperationId, intent.PackageVersion, null, step.Record.Intent,
                intent.PackageId, intent.BuildId, intent.PackageVersion);
        if (step.Receiver != nameof(RecordAuditPackageBuildResult))
            return null;
        var checkpoint = await services.GetRequiredService<IAuditPackageBuildOutputs>().ReadAsync(tenant,
            intent.BuildId, ct).ConfigureAwait(false);
        if (checkpoint is null)
            throw new SourceFactVerificationException("The successful build checkpoint is not visible yet.");
        if (checkpoint.Source != step.Record.Source || checkpoint.Intent != step.Record.Intent)
            throw new ImmutableContentIntegrityException("The build checkpoint belongs to another admitted source.");
        var output = await PackageContent.ReadAsync<AuditPackageBuildOutput>(content, tenant,
            checkpoint.VerifiedOutput, ct).ConfigureAwait(false);
        return new RecordAuditPackageBuildResult(step.CommandId, step.Record.Source, target,
            step.Record.Key.RootOperationId, intent.PackageVersion, null, step.Record.Intent,
            intent.PackageId, intent.BuildId, output);
    }
}
