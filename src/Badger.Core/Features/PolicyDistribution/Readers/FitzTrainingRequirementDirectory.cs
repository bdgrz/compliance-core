using Cntryl.Fitz;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Rules;
using Badger.Features.Exports.Commands;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Projections;
namespace Badger.Features.PolicyDistribution.Readers;

/// <summary>The program catalog of training requirements: a projection of the requirement owners' latest versions.</summary>
sealed class FitzTrainingRequirementDirectory(IKvClient client, IImmutableContentStore content)
    : FitzKvProjectionStore(client, "kv://bdgrz/training-requirement-directory/projection-v1", ProjectorName),
        ITrainingRequirementDirectoryReader, ITrainingRequirementDirectoryProjection
{
    public const string ProjectorName = "TrainingRequirementDirectoryV1";

    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
        base.LoadCheckpointAsync(new CheckpointIdentity(ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), TrainingRequirement.Area)), ct);

    public async ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        if (domainEvent is not TrainingRequirementDefined defined)
            return;
        var view = await TrainingRequirementRules.ViewAsync(content, defined, defined.Version, ct).ConfigureAwait(false);
        var current = await TrainingRequirementDirectorySchema.Requirements.GetAsync(Transaction,
            defined.RequirementId, ct).ConfigureAwait(false);
        if (current is null)
            await TrainingRequirementDirectorySchema.Requirements.InsertAsync(Transaction, view, ct)
                .ConfigureAwait(false);
        else if (current.Version < view.Version)
            await TrainingRequirementDirectorySchema.Requirements.ReplaceAsync(Transaction, current, view, ct)
                .ConfigureAwait(false);
    }

    public async ValueTask<Page<TrainingRequirementView>> ListProgramAsync(Uuid tenantId, Uuid programId, int limit,
        string? cursor, CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        return (await TrainingRequirementDirectorySchema.Requirements.QueryAsync(tx,
            TrainingRequirementDirectorySchema.ByProgramIdentifier.Query().WithPrefix(programId.ToString())
                .Take(Math.Clamp(limit, 1, 200)).After(cursor), ct).ConfigureAwait(false)).ToPortiaPage();
    }
}
