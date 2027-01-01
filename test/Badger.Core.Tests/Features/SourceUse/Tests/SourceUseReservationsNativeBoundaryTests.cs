using System.Collections;
using System.Reflection;
using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.SourceUse.Tests;

public sealed class SourceUseReservationsNativeBoundaryTests
{
    [Fact]
    public void ShouldRetainOnlyLiveAndSelectedSlotsGivenLongSettledReservationHistory()
    {
        // Arrange
        var owner = new FirmStaffRecord(Uuid.CreateVersion4()).Stream;
        var uses = new SourceUseReservations(owner);

        // Act
        for (var index = 0; index < 128; index++)
        {
            var operation = new OperationProvenance(Uuid.CreateVersion4(), Uuid.CreateVersion4(), null,
                "Native boundary fixture", ActorReference.ForPlatformOperator(Uuid.CreateVersion4(), "Operator"),
                owner, "initial", 0, new string('a', 64), DateTimeOffset.UtcNow, owner, owner);
            var intent = new ImmutableContentRef(Uuid.CreateVersion4(), new string('b', 64), 2,
                "application/json", SourceUseAuthorizationIntent.Schema);
            uses.ApplyGranted(SourceUsePurpose.ProfessionalDutyRecording,
                new FirmStaffProfessionalDutyUseAuthorized(owner, 1, 1, intent, null, operation, null, null));
            uses.ApplySettled(SourceUsePurpose.ProfessionalDutyRecording,
                new FirmStaffProfessionalDutyUseSettled(owner, 1, 1, intent, null,
                    operation with { LogicalId = Uuid.CreateVersion4() }, null, null));
        }
        var retained = typeof(SourceUseReservations).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(uses) is ICollection { Count: > 1 }).ToArray();

        // Assert
        Assert.Equal(128UL, uses.Generation);
        Assert.False(uses.HasActiveUse);
        Assert.Empty(uses.ActiveUses);
        Assert.Empty(retained);
    }
}
