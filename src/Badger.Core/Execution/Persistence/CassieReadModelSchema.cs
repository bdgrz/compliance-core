using Cntryl.Cassie.Connection;
using Badger.Features.Programs.Projections;
using Badger.Features.Boundaries.Projections;
using Badger.Features.Snapshots.Projections;
using Badger.Features.AccessControl.Projections;
using Badger.Features.MethodologyTemplates.Projections;
using Badger.Features.Work.Projections;
using Badger.Features.Workforce.Projections;

namespace Badger.Execution.Persistence;

static class CassieReadModelSchema
{
    internal static IReadOnlyList<string> Statements { get; } =
    [
        .. CassieAccessControlSchema.Statements,
        .. CassieProgramSchema.Statements,
        .. CassieBoundarySchema.Statements,
        .. CassieSnapshotSchema.Statements,
        .. CassieWorkforceSchema.Statements,
        .. CassieMethodologyTemplateSchema.Statements,
        .. CassieRemediationWorkSchema.Statements,
    ];

    public static async Task InitializeAsync(CassieDataSource source, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        await using var connection = await source.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        foreach (var statement in Statements)
        {
            command.CommandText = statement;
            _ = await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }
}
