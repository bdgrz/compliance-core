using System.Collections;
using System.Reflection;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.Providers.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.Providers.Tests;

public sealed class ProviderGapNativeBoundaryTests
{
    [Fact]
    public async Task ShouldRetainOnlyCurrentGapAuthorityGivenManyRealAcceptedRiskAdmissions()
    {
        // Arrange
        await using var host = await ProviderAssuranceHost.CreateAsync();
        var registration = await host.RecordGapAsync();
        var first = Uuid.Empty;

        // Act
        for (var index = 0; index < 105; index++)
        {
            var acceptance = await host.AcceptRiskAsync();
            var link = Uuid.CreateVersion4();
            if (index == 0)
                first = link;
            var admitted = await host.LinkRequestAsync(registration.GapId, index + 1, acceptance.RiskId,
                acceptance.AcceptanceId, link);
            Assert.True(admitted.IsSuccess, admitted.Error?.Message);
            Assert.Equal(link, admitted.Value.OperationId);
        }
        await using var scope = host.Services.CreateAsyncScope();
        var gap = await scope.ServiceProvider.GetRequiredService<ProviderGapReader>()
            .ReadAsync(host.Tenant, host.ProviderId, registration.GapId, ct: TestContext.Current.CancellationToken);
        var retained = gap.Owner.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(field => field.GetValue(gap.Owner) is ICollection { Count: > 2 }).ToArray();

        // Assert
        Assert.Equal(106, gap.Revision);
        Assert.True(gap.IsOpen);
        Assert.NotNull(gap.AdmissionOf(first));
        Assert.Equal(106, (await host.FactsAsync(gap.Stream)).Count);
        Assert.Empty(retained);
    }
}
