using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class ActivateTenantIdentityTests
{
    [Fact]
    public async Task ShouldRejectChangedOriginalBootstrapGivenSameActivationIdentityAfterSuccess()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedAsync();
        var id = Uuid.CreateVersion4();
        var first = Command(id, fixture.TenantId, fixture.UserId);
        var handler = fixture.Handler();
        Assert.True((await handler.HandleAsync(Fixture.Context(first, id), CancellationToken.None)).IsSuccess);

        // Act
        var result = await handler.HandleAsync(Fixture.Context(Command(id, fixture.TenantId, Uuid.CreateVersion4()), id),
            CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        var current = await fixture.Reader.HydrateAsync(new Tenant(fixture.TenantId), TestContext.Current.CancellationToken);
        Assert.True(current.IsActive);
        Assert.Equal(3UL, current.CommittedStreamPosition);
    }

    // This adapter lets the behavioral RED run before the typed CommandId constructor exists. The old shape
    // uses the same explicit execution identity; the new shape additionally carries that same id in the command.
    static ActivateTenant Command(Uuid commandId, Uuid tenantId, Uuid userId)
    {
        var constructor = typeof(ActivateTenant).GetConstructors().Single();
        var arguments = constructor.GetParameters().Select(parameter => Value(parameter.Name!)).ToArray();
        return (ActivateTenant)constructor.Invoke(arguments);

        object? Value(string name) => name switch
        {
            "CommandId" => commandId,
            "TenantId" => tenantId,
            "FirstAdministratorUserId" => userId,
            "FirstAdministratorEmail" => null,
            _ => throw new InvalidOperationException("Unexpected activation constructor parameter."),
        };
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly IAggregateWriter _writer;
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid UserId { get; } = Uuid.CreateVersion4();
        public IAggregateReader Reader { get; }

        public Fixture()
        {
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(new InMemoryEventStore());
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(new InMemoryKvClient()));
            services.AddScoped<NativeOperationExecutor>();
            services.AddPortia();
            _provider = services.BuildServiceProvider();
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            _writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        }
        public ActivateTenantHandler Handler() => ActivatorUtilities.CreateInstance<ActivateTenantHandler>(_scope.ServiceProvider);
        public static Cntryl.Portia.RequestContext<ActivateTenant> Context(ActivateTenant request, Uuid id) =>
            new(request, new RequestDispatchContext(RequestActor.System, metadata: new RequestMetadata(id, id)));
        public async Task SeedAsync()
        {
            var context = new RequestDispatchContext(RequestActor.System);
            var tenant = new Tenant(TenantId);
            Assert.True(tenant.Register(UserId, "Company", "company", creatorIsAdministrator: true).IsSuccess);
            Assert.True(tenant.ConfirmSlug("company").IsSuccess);
            await _writer.SaveAsync(tenant, context);
            var member = new Member(TenantId, UserId);
            Assert.True(member.Register().IsSuccess);
            var designation = Uuid.CreateVersion4();
            var primaries = new PrimaryOrgAdmins(TenantId, designation);
            Assert.True(primaries.Designate(designation, UserId, member.MembershipEpisodeId).IsSuccess);
            Assert.True(member.MarkPrimary(designation, member.MembershipEpisodeId).IsSuccess);
            Assert.True(primaries.RecordOutcome(designation, UserId, member.MembershipEpisodeId, null).IsSuccess);
            await _writer.SaveAsync(member, context);
            await _writer.SaveAsync(primaries, context);
            var assignment = new TeamMember(TenantId, BuiltInRbac.AdministratorsTeamId(TenantId), RbacIds.Member(TenantId, UserId));
            Assert.True(assignment.Assign(member.MembershipEpisodeId).IsSuccess);
            await _writer.SaveAsync(assignment, context);
        }
        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }
}
