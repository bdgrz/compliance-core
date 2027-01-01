using System.Reflection;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class TenantManagerNativeBoundaryTests
{
    [Fact]
    public async Task ShouldRetainOnlyLiveAvailableOrSelectedAuthorityGivenManyCompletedAdministratorRemovals()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var actor = await host.AddAdministratorAsync();
        _ = await host.AddAdministratorAsync();
        for (var index = 0; index < 16; index++)
        {
            var member = await host.AddMemberAsync();
            var assigned = await host.AssignAsync(actor, member);
            Assert.True(assigned.IsSuccess, assigned.Error?.Message);
            Assert.Equal(ProcessState.Completed, (await host.DriveAsync(assigned.Value!.OperationId)).State);
            var removed = await host.RemoveAsync(actor, member);
            Assert.True(removed.IsSuccess, removed.Error?.Message);
            Assert.Equal(ProcessState.Completed, (await host.DriveAsync(removed.Value!.OperationId)).State);
        }

        // Act
        var guard = await host.GuardAsync();
        var history = typeof(TenantManagerGuard).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(guard) is global::System.Collections.ICollection { Count: > 2 })
            .Select(field => field.Name).ToArray();

        // Assert
        Assert.Equal(2, guard.AvailableCount);
        Assert.Equal(0, guard.PendingCount);
        Assert.Empty(history);
    }

    [Fact]
    public async Task ShouldKeepNeutralEpisodeHistoryOutsideDefaultAuthorityGivenManyNonAdministratorSuspensions()
    {
        // Arrange
        await using var host = new AdministratorTransitionHost();
        var actor = await host.AddAdministratorAsync();
        for (var index = 0; index < 16; index++)
        {
            var member = await host.AddMemberAsync();
            var suspended = await host.SuspendAsync(actor, member);
            Assert.True(suspended.IsSuccess, suspended.Error?.Message);
            Assert.Equal(ProcessState.Completed, (await host.DriveAsync(suspended.Value!.OperationId)).State);
            Assert.True((await host.MemberAsync(member)).IsSuspended);
        }

        // Act
        var guard = await host.GuardAsync();
        var history = typeof(TenantManagerGuard).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(guard) is global::System.Collections.ICollection { Count: > 1 })
            .Select(field => field.Name).ToArray();

        // Assert
        Assert.Equal(1, guard.AvailableCount);
        Assert.Equal(0, guard.PendingCount);
        Assert.Empty(history);
    }
}
