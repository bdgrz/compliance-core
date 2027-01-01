using System.Text.Json;
using Cntryl.Cassie.Commands;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Workforce.Projections;
using Badger.Features.Workforce.Models;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Events;
namespace Badger.Tests.Features.Workforce.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class CassiePersonDirectoryTests
{
    static readonly DateTimeOffset Now = new(2026, 9, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldUseOnlyUniqueTenantCorrelationGivenNameChangesAndUnlinking()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassiePersonDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var first = Recorded(tenantId, "Ada");
        var second = Recorded(tenantId, "Other person");
        var actor = first.Actor;

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(second, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(new PersonMembershipCorrelated(tenantId, first.PersonId,
                2, userId, actor, Now), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Equal("Ada", await directory.ReadAsync(tenantId, userId, TestContext.Current.CancellationToken));
        Assert.Null(await directory.ReadAsync(Uuid.CreateVersion4(), userId, TestContext.Current.CancellationToken));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(new PersonRevised(tenantId, first.PersonId, 3,
                "Ada King", null, actor, Now), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(new PersonMembershipCorrelated(tenantId, second.PersonId,
                2, userId, actor, Now), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        Assert.Null(await directory.ReadAsync(tenantId, userId, TestContext.Current.CancellationToken));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(new PersonMembershipCorrelated(tenantId, second.PersonId,
                3, null, actor, Now), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        Assert.Equal("Ada King", await directory.ReadAsync(tenantId, userId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldPageByNameAndKeepTenantsSeparateGivenSharedProjection()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassiePersonDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var otherTenantId = Uuid.CreateVersion4();
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            foreach (var index in Enumerable.Range(1, 201))
                await directory.ApplyAsync(Recorded(tenantId, $"Person {index:D3}"), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var first = await directory.ListAsync(tenantId, 200, null, TestContext.Current.CancellationToken);
        var second = await directory.ListAsync(tenantId, 200, first.NextCursor, TestContext.Current.CancellationToken);
        var alien = await directory.ListAsync(otherTenantId, 200, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(200, first.Items.Length);
        Assert.Equal("Person 001", first.Items[0].DisplayName);
        Assert.Equal("Person 201", Assert.Single(second.Items).DisplayName);
        Assert.Empty(alien.Items);
        Assert.All(first.Items, item => Assert.Equal("manual", item.SourceKind));
    }

    [Fact]
    public async Task ShouldApplyRevisionAndRejectOutOfOrderRevisionGivenRecordedPerson()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassiePersonDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var recorded = Recorded(tenantId, "Ada Lovelace");
        var editor = ActorReference.ForMember(Uuid.CreateVersion4(), "Editor");
        PersonRevised revised = new(tenantId, recorded.PersonId, 2, "Ada King",
            "ada@example.com", editor, Now.AddMinutes(1));
        var skipped = revised with { Revision = 4 };

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(recorded, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(revised, TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await directory.ApplyAsync(skipped, TestContext.Current.CancellationToken));
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var current = await directory.GetAsync(tenantId, recorded.PersonId, TestContext.Current.CancellationToken);
        var alien = await directory.GetAsync(Uuid.CreateVersion4(), recorded.PersonId, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(current);
        Assert.Equal(2, current.Revision);
        Assert.Equal("Ada King", current.DisplayName);
        Assert.Equal("ada@example.com", current.WorkEmail);
        Assert.Equal(editor, current.LastChangedBy);
        Assert.Null(alien);
    }

    [Fact]
    public async Task ShouldProjectMembershipCorrelationAndKeepItAcrossRevisionGivenRecordedPerson()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var directory = new CassiePersonDirectory(database.Database);
        var tenantId = Uuid.CreateVersion4();
        var recorded = Recorded(tenantId, "Ada Lovelace");
        var editor = ActorReference.ForMember(Uuid.CreateVersion4(), "Editor");
        var userId = Uuid.CreateVersion4();

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(recorded, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(new PersonMembershipCorrelated(tenantId, recorded.PersonId, 2,
                userId, editor, Now.AddMinutes(1)), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(new PersonRevised(tenantId, recorded.PersonId, 3, "Ada King",
                null, editor, Now.AddMinutes(2)), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var current = await directory.GetAsync(tenantId, recorded.PersonId, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(current);
        Assert.Equal(3, current.Revision);
        Assert.Equal(userId, current.CorrelatedUserId);
        Assert.Equal(editor, current.LastChangedBy);
    }

    [Fact]
    public async Task ShouldRefuseNativeReplacementWithoutMutationGivenPreviousPersonIdentityDiffers()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var fixture = await AttestWorkforceManagementWallTests.Fixture.CreateAsync();
        await using var scope = fixture.Provider.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        var source = new Person(fixture.TenantId, fixture.PersonId).Stream;
        await using var directory = new CassiePersonDirectory(database.Database,
            scope.ServiceProvider.GetRequiredService<PersonReader>());
        var checkpoint = ProjectionCheckpoint.Start;
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(fixture.TenantId), checkpoint), TestContext.Current.CancellationToken))
        {
            await foreach (var record in events.ReadAsync(source, 0))
            {
                await directory.ApplyAsync(record.Event, TestContext.Current.CancellationToken);
                checkpoint = new ProjectionCheckpoint(record.NextCursor);
            }
            await batch.CommitAsync(checkpoint, TestContext.Current.CancellationToken);
        }
        var previous = Assert.IsType<PersonView>(await directory.GetAsync(fixture.TenantId, fixture.PersonId, TestContext.Current.CancellationToken));
        var foreignPersonId = Uuid.CreateVersion4();
        var poisoned = JsonSerializer.Serialize(previous with { PersonId = foreignPersonId },
            ComplianceCoreJsonContext.Default.PersonView);
        await using (var connection = await database.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE workforce_people SET row_json = @json WHERE model_id = @person";
            _ = command.Parameters.Add(new CassieParameter { ParameterName = "json", Value = poisoned });
            _ = command.Parameters.Add(new CassieParameter { ParameterName = "person", Value = fixture.PersonId.ToString() });
            Assert.Equal(1, await command.ExecuteNonQueryAsync(cancellationToken: TestContext.Current.CancellationToken));
        }
        var changed = await fixture.ExecuteAsync("person_details");
        Assert.True(changed.IsSuccess, changed.Error?.Message);
        PersonDetailsChanged? next = null;
        await foreach (var record in events.ReadAsync(source, 0))
            if (record.Event is PersonDetailsChanged details)
                next = details;
        Assert.NotNull(next);
        Assert.True(next.Changed);
        Assert.Equal(previous.Revision + 1, next.Header.Revision);
        Assert.Equal(fixture.PersonId, next.Header.PersonId);
        Assert.Equal(fixture.TenantId, next.Header.TenantId);
        var verified = await scope.ServiceProvider.GetRequiredService<PersonReader>().ReadFactAsync(next, TestContext.Current.CancellationToken);
        Assert.Equal("Ada King", verified.DisplayName);

        // Act
        await using (await directory.BeginAsync(new ProjectionBatchContext(Identity(fixture.TenantId), checkpoint), TestContext.Current.CancellationToken))
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await directory.ApplyAsync(next, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal(checkpoint, await directory.LoadCheckpointAsync(fixture.TenantId, TestContext.Current.CancellationToken));
        await using var afterConnection = await database.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var afterCommand = afterConnection.CreateCommand();
        afterCommand.CommandText = "SELECT row_json FROM workforce_people WHERE model_id = @person";
        _ = afterCommand.Parameters.Add(new CassieParameter { ParameterName = "person", Value = fixture.PersonId.ToString() });
        Assert.Equal(poisoned, Assert.IsType<string>(await afterCommand.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken)));
        var retained = Assert.IsType<PersonView>(await directory.GetAsync(fixture.TenantId, fixture.PersonId, TestContext.Current.CancellationToken));
        Assert.Equal(foreignPersonId, retained.PersonId);
        Assert.Equal(previous.Revision, retained.Revision);
        Assert.Equal(previous.DisplayName, retained.DisplayName);
    }

    static PersonRecorded Recorded(Uuid tenantId, string name) => new(tenantId,
        Uuid.CreateVersion4(), name, null,
        ActorReference.ForMember(Uuid.CreateVersion4(), "Author"), Now);

    static CheckpointIdentity Identity(Uuid tenantId) => new("PersonDirectoryV2",
        EventStreamPattern.ForPattern(tenantId.ToString(), "people"));
}
