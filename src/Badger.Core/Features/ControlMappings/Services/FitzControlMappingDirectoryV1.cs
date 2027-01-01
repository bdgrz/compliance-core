using Cntryl.Fitz;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.ControlMappings.Aggregates;
using Badger.Features.ControlMappings.Events;
using Badger.Features.ControlMappings.Models;
using Badger.Features.ControlMappings.Projections;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Exports.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.ControlMappings.Services;

/// <summary>Projects every program's mapping views for coverage and list reads.</summary>
sealed class FitzControlMappingDirectoryV1(IKvClient client, IImmutableContentStore content)
    : FitzKvProjectionStore(client, "kv://bdgrz/control-mapping-directory-v1/projection",
            ProjectorName),
        IControlMappingDirectoryReader, IControlMappingDirectoryProjection
{
    public const string ProjectorName = "ControlMappingDirectoryV1";
    public const string SourceArea = "control-criterion-mappings";

    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
        CancellationToken ct = default) =>
        base.LoadCheckpointAsync(new CheckpointIdentity(ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), SourceArea)), ct);

    public async ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var lineId = domainEvent switch
        {
            ControlCriterionMappingProposed proposed => ControlCriterionMapping.IdentityOf(proposed.TenantId,
                proposed.ProgramId, proposed.ControlId, proposed.EditionId, proposed.CriterionIdentifier),
            ControlCriterionMappingReviewed reviewed => ControlCriterionMapping.IdentityOf(reviewed.TenantId,
                reviewed.ProgramId, reviewed.ControlId, reviewed.EditionId, reviewed.CriterionIdentifier),
            ControlCriterionMappingRetired retired => ControlCriterionMapping.IdentityOf(retired.TenantId,
                retired.ProgramId, retired.ControlId, retired.EditionId, retired.CriterionIdentifier),
            _ => throw new ArgumentException("The event is not a control mapping event.",
                nameof(domainEvent)),
        };
        var current = await ControlCoverageDirectorySchema.Mappings.GetAsync(Transaction,
            lineId, ct).ConfigureAwait(false);
        _ = MappingLineTransitions.Next(MappingLineContent.Owner(domainEvent),
            current is null ? new MappingLineHeader(0, 0, Uuid.Empty, null, null, false) : MappingLineContent.Header(current), domainEvent);
        var decoded = await MappingLineContent.ReadAsync(content, domainEvent, ct).ConfigureAwait(false);
        var next = ControlCriterionMappingReducer.Apply(current, decoded.Change);
        MappingLineContent.ValidateCurrent(decoded.Current, MappingLineContent.Current(next));
        if (((IMappingLineFact)domainEvent).Header != MappingLineContent.Header(next))
            throw new ImmutableContentIntegrityException("The projected current authority has another native header.");
        if (next.Revision != (current?.Revision ?? 0) + 1)
            throw new InvalidOperationException(
                "A control mapping revision cannot project before its predecessor.");
        if (current is null)
            await ControlCoverageDirectorySchema.Mappings.InsertAsync(Transaction, next, ct)
                .ConfigureAwait(false);
        else
            await ControlCoverageDirectorySchema.Mappings.ReplaceAsync(Transaction, current,
                next, ct).ConfigureAwait(false);
    }

    public async ValueTask<Page<ControlCriterionMappingView>> ListProgramAsync(Uuid tenantId,
        Uuid programId, int limit, string? cursor, CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        return (await ControlCoverageDirectorySchema.Mappings.QueryAsync(tx,
            ControlCoverageDirectorySchema.MappingsByProgram.Query()
                .WithPrefix(programId.ToString()).Take(Math.Clamp(limit, 1, 200))
                .After(cursor), ct).ConfigureAwait(false)).ToPortiaPage();
    }
}
