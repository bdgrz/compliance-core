using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class GrantAccessReplayTests
{
    [Fact]
    public async Task ShouldReplayWithoutReselectingRetiredMemberOrRoleGivenOriginalAcceptedGrant()
    {
        // Arrange
        await using var fixture = new Fixture();
        var request = fixture.Request();
        var handler = fixture.Handler();
        Assert.True((await handler.HandleAsync(fixture.Context(request), CancellationToken.None)).IsSuccess);
        fixture.Members.Available = false;
        fixture.Validator.Available = false;

        // Act
        var result = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);
        var grant = await fixture.Reader.HydrateAsync(new AccessGrant(request.TenantId, request.GrantId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(1UL, grant.CommittedStreamPosition);
        Assert.False(grant.IsRevoked);
    }

    [Fact]
    public async Task ShouldKeepRevocationAndOriginalEpisodeGivenRetryAfterAuthorityRetirement()
    {
        // Arrange
        await using var fixture = new Fixture();
        var request = fixture.Request();
        var handler = fixture.Handler();
        Assert.True((await handler.HandleAsync(fixture.Context(request), CancellationToken.None)).IsSuccess);
        var grant = await fixture.Reader.HydrateAsync(new AccessGrant(request.TenantId, request.GrantId), TestContext.Current.CancellationToken);
        Assert.True(grant.Revoke(ActorReference.ForMember(Uuid.CreateVersion4(), "Administrator"), DateTimeOffset.UtcNow).IsSuccess);
        await fixture.Writer.SaveAsync(grant, fixture.Context(request), TestContext.Current.CancellationToken);
        fixture.Members.Available = false;

        // Act
        var result = await handler.HandleAsync(fixture.Context(request), CancellationToken.None);
        var current = await fixture.Reader.HydrateAsync(new AccessGrant(request.TenantId, request.GrantId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.True(current.IsRevoked);
        Assert.Equal(fixture.Members.Episode, current.MembershipEpisodeId);
        Assert.Equal(2UL, current.CommittedStreamPosition);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly Uuid _tenant = Uuid.CreateVersion4();
        readonly ClaimsPrincipal _actor = new(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())], "BdgrzSession"));
        public MemberEligibility Members { get; } = new();
        public ProposalValidator Validator { get; } = new();
        public IAggregateReader Reader { get; }
        public IAggregateWriter Writer { get; }
        public Fixture()
        {
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(new InMemoryEventStore());
            services.AddSingleton<IMemberAccessEligibility>(Members);
            services.AddSingleton<IAccessGrantProposalValidator>(Validator);
            services.AddPortia();
            _provider = services.BuildServiceProvider();
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        }
        public GrantAccessHandler Handler() => ActivatorUtilities.CreateInstance<GrantAccessHandler>(_scope.ServiceProvider);
        public Cntryl.Portia.RequestContext<GrantAccess> Context(GrantAccess request) => new(request, _actor);
        public GrantAccess Request() => new(_tenant, Uuid.CreateVersion4(), new(
            new(AccessGrantPrincipalKind.Member, Uuid.CreateVersion4()), Uuid.CreateVersion4(),
            new(AccessGrantScopeKind.Program, Uuid.CreateVersion4()), new("manual", "review"),
            DateTimeOffset.UtcNow.AddDays(-1), null));
        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }
    sealed class MemberEligibility : IMemberAccessEligibility
    {
        public bool Available { get; set; } = true;
        public Uuid Episode { get; } = Uuid.CreateVersion4();
        public ValueTask<bool> IsEligibleAsync(Uuid tenantId, Uuid userId, CancellationToken ct = default) => ValueTask.FromResult(Available);
        public ValueTask<Uuid?> GetMembershipEpisodeIdAsync(Uuid tenantId, Uuid memberId, CancellationToken ct = default) =>
            ValueTask.FromResult<Uuid?>(Available ? Episode : null);
    }
    sealed class ProposalValidator : IAccessGrantProposalValidator
    {
        public bool Available { get; set; } = true;
        public ValueTask<Result> ValidateAsync(Uuid tenantId, AccessGrantProposal proposal, CancellationToken ct = default) =>
            ValueTask.FromResult(Available ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Validation, "Current role unavailable.")));
    }
}
