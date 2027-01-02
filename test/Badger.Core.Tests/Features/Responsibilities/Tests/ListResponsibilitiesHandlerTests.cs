using System.Security.Claims;
using Badger.Features.Responsibilities.Handlers;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Queries;
using Badger.Features.Responsibilities.Readers;
using Badger.Features.Responsibilities.Rules;
using Cntryl.Portia;

namespace Badger.Tests.Features.Responsibilities.Tests;

public sealed class ListResponsibilitiesHandlerTests
{
    static readonly Uuid Tenant = Uuid.CreateVersion4();
    static readonly Uuid Record = Uuid.CreateVersion4();
    static readonly Uuid Version = Uuid.CreateVersion4();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReturnTransientConflictGivenProjectionIsBehindMinimumRevision(bool projected)
    {
        // Arrange
        var request = new ListResponsibilities(Tenant, "boundary", Record, Version, 1, MinimumRevision: 2);
        var view = projected
            ? new ResponsibilitySetView(Tenant, ResponsibilitySet.IdFor(Tenant, request.Scope), request.Scope, 1, [])
            : null;

        // Act
        var result = await HandleAsync(request, view);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.True(result.Error.IsTransient);
    }

    [Fact]
    public async Task ShouldReturnEmptySetGivenNothingProjectedAndNoMinimumRevision()
    {
        // Arrange
        var request = new ListResponsibilities(Tenant, "boundary", Record, Version, 1);

        // Act
        var result = await HandleAsync(request, null);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value!.Revision);
    }

    static ValueTask<Result<ResponsibilitySetView>> HandleAsync(ListResponsibilities request,
        ResponsibilitySetView? view) => new ListResponsibilitiesHandler(new FixedDirectory(view), new AllowedScope())
        .HandleAsync(new RequestContext<ListResponsibilities>(request, new ClaimsPrincipal()),
            TestContext.Current.CancellationToken);

    sealed class FixedDirectory(ResponsibilitySetView? view) : IResponsibilitySetDirectory
    {
        public ValueTask<ResponsibilitySetView?> GetAsync(Uuid tenantId, ResponsibilityScope scope,
            CancellationToken ct = default) => ValueTask.FromResult(view);
    }

    sealed class AllowedScope : IResponsibilityScopeValidator
    {
        public ValueTask<Result> ValidateAsync(Uuid tenantId, ResponsibilityScope scope,
            CancellationToken ct = default) => ValueTask.FromResult(Result.Success);
    }
}
