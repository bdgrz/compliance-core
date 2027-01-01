using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Changes.Services;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Changes.Readers;
using Badger.Features.Incidents.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Handlers;
using Badger.Features.Incidents.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Operations.Tests;

public sealed class TypeIIPeriodCloseHistoryReceiptTests
{
    static readonly DateTimeOffset Cut = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRequireCompleteLegacyIncidentPrefixGivenControlledBrokerReceiptCut(bool nonPrefix)
    {
        // Arrange
        await using var fixture = new IncidentNativeFixture();
        fixture.Clock.Now = Cut.AddDays(-1);
        var body = fixture.Body() with { HandlingClass = "internal" };
        await fixture.SeedAsync(body);
        fixture.Clock.Now = Cut.AddHours(-1);
        Assert.True((await new ReviseComplianceIncidentHandler(fixture.Operations).HandleAsync(fixture.Context(
            new ReviseComplianceIncident(Uuid.CreateVersion4(), fixture.Tenant, fixture.Program, fixture.Incident, 1,
                body with { Description = "Independent revised description." }, "Clarify observed scope.")), CancellationToken.None)).IsSuccess);
        var facts = await fixture.FactsAsync();
        var receipts = new ScriptedNativeEventReceipts();
        var stream = new EventStreamAddress(fixture.Tenant.ToString(), ComplianceIncident.Area, fixture.Incident.ToString());
        await foreach (var record in fixture.Events.ReadAsync(stream, 0, CancellationToken.None))
            receipts.Record(record, (record.ResourceOffset == 0) == nonPrefix ? Cut.AddMilliseconds(1) : Cut.AddMilliseconds(-1));
        var incidents = new ComplianceIncidentReader(fixture.Reader, fixture.Events, fixture.Content, receipts);
        var history = new TypeIIPeriodCloseHistory(fixture.Events, new RestrictedComplianceRecordVisibility(new NeverNeededPermissions()),
            new SignificantChangeReader(fixture.Reader, fixture.Events, fixture.Content, receipts), fixture.Content, incidents, receipts);
        var period = new TypeIIPeriodView(fixture.Tenant, fixture.Program, Uuid.CreateVersion4(), "observing", 1, Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), 1, new string('a', 64), new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31),
            Uuid.CreateVersion4(), new string('b', 64), [], [], [], [], null, [], [], RbacIds.Member(fixture.Tenant, fixture.User), "Recorder", Cut);
        IReadOnlyList<TypeIIPeriodCloseNativeSource>? captured = null;

        // Act
        var failure = await Record.ExceptionAsync(async () => captured = (await history.ReadAsync(period,
            new ClaimsPrincipal(new ClaimsIdentity()), Cut, CancellationToken.None)).Records);

        // Assert
        if (nonPrefix)
            Assert.IsType<ImmutableContentIntegrityException>(failure);
        else
        {
            Assert.Null(failure);
            var source = Assert.Single(captured!);
            Assert.Equal(facts[0].Metadata.EventId, source.Fact.EventId);
            Assert.Equal(Cut.AddMilliseconds(-1), source.RecordedAt);
            Assert.NotEmpty(source.ContentBlobs!);
        }
    }

    sealed class NeverNeededPermissions : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission, CancellationToken ct = default) =>
            throw new InvalidOperationException("Internal source history does not require a restricted permission lookup.");
    }
}
