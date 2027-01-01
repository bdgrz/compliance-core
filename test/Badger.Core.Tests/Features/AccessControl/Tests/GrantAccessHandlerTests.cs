using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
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
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class GrantAccessHandlerTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid UserId = Uuid.CreateVersion4();
    static readonly Uuid PrincipalMemberId = Uuid.CreateVersion4();
    static readonly Uuid RoleId = Uuid.CreateVersion4();
    static readonly Uuid GrantId = Uuid.CreateVersion4();
    static readonly DateTimeOffset EffectiveFrom = new(2026, 10, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldBindMemberGrantToCurrentMembershipEpisodeGivenValidProposal()
    {
        // Arrange
        await using var provider = CreateProvider();
        var episodeId = Uuid.CreateVersion4();
        var handler = new GrantAccessHandler(provider.GetRequiredService<IAggregateExecutor>(),
            new ValidProposalValidator(), new TestMemberAccessEligibility(episodeId, episodeId), provider.GetRequiredService<IAggregateReader>());
        var request = Request();

        // Act
        var result = await handler.HandleAsync(new RequestContext<GrantAccess>(request, Actor()),
            CancellationToken.None);
        var history = new List<DomainEvent>();
        await foreach (var record in provider.GetRequiredService<IEventStore>()
                           .ReadAsync(new AccessGrant(TenantId, GrantId).Stream, 0))
            history.Add(record.Event);

        // Assert
        Assert.True(result.IsSuccess);
        var issued = Assert.IsType<AccessGrantIssued>(Assert.Single(history));
        Assert.Equal(episodeId, issued.MembershipEpisodeId);
    }

    [Fact]
    public async Task ShouldRejectMemberGrantGivenMembershipEpisodeChangesDuringValidation()
    {
        // Arrange
        await using var provider = CreateProvider();
        var firstEpisodeId = Uuid.CreateVersion4();
        var secondEpisodeId = Uuid.CreateVersion4();
        var handler = new GrantAccessHandler(provider.GetRequiredService<IAggregateExecutor>(),
            new ValidProposalValidator(), new TestMemberAccessEligibility(firstEpisodeId, secondEpisodeId), provider.GetRequiredService<IAggregateReader>());

        // Act
        var result = await handler.HandleAsync(new RequestContext<GrantAccess>(Request(), Actor()),
            CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(result.Error).Kind);
        await foreach (var record in provider.GetRequiredService<IEventStore>()
                           .ReadAsync(new AccessGrant(TenantId, GrantId).Stream, 0))
            Assert.IsNotType<AccessGrantIssued>(record.Event);
    }

    static GrantAccess Request() => new(TenantId, GrantId, new AccessGrantProposal(
        new AccessGrantPrincipal(AccessGrantPrincipalKind.Member, PrincipalMemberId), RoleId,
        new AccessGrantScope(AccessGrantScopeKind.Program, Uuid.CreateVersion4()),
        new AccessGrantSource("manual", "access-review"), EffectiveFrom, null));

    static ClaimsPrincipal Actor() => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", UserId.ToString())], "BdgrzSession"));

    static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        var events = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddPortia();
        return services.BuildServiceProvider();
    }

    sealed class ValidProposalValidator : IAccessGrantProposalValidator
    {
        public ValueTask<Result> ValidateAsync(Uuid tenantId, AccessGrantProposal proposal,
            CancellationToken ct = default) => ValueTask.FromResult(Result.Success);
    }

    sealed class TestMemberAccessEligibility(params Uuid?[] episodes) : IMemberAccessEligibility
    {
        int _episodeIndex;

        public ValueTask<bool> IsEligibleAsync(Uuid tenantId, Uuid userId,
            CancellationToken ct = default) => ValueTask.FromResult(true);

        public ValueTask<Uuid?> GetMembershipEpisodeIdAsync(Uuid tenantId, Uuid memberId,
            CancellationToken ct = default)
        {
            var index = Math.Min(_episodeIndex++, episodes.Length - 1);
            return ValueTask.FromResult(episodes[index]);
        }
    }
}
