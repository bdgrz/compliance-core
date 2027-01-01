using System.Collections;
using System.Reflection;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.Operations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Operations.Tests;

public sealed class TypeIICalendarCompactionTests
{
    [Fact]
    public async Task ShouldKeepCalendarOwnerBoundedGivenLifetimeReleasedReservations()
    {
        // Arrange
        const int count = 32;
        await using var fixture = new TypeIIRangeFixture();
        var roots = new List<Uuid>();
        for (var index = 0; index < count; index++)
        {
            var root = await fixture.StartPeriodAsync(Uuid.CreateVersion4());
            roots.Add(root);
            await fixture.FreezeCloseAsync(root);
            await fixture.Host.ReleaseAsync<ObservationPeriodCloseFrozen>(fixture.StreamOf(root));
        }

        // Act
        var ordinary = await fixture.CalendarAsync();
        var owner = ordinary.Owner;
        var selected = await fixture.CalendarAsync(roots[0], roots[^1]);
        var facts = await fixture.Host.EventsAsync<DomainEvent>(fixture.CalendarStream);
        var retained = typeof(TypeIIObservationCalendar).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(field => field.GetValue(owner) is ICollection { Count: > 0 }).ToArray();

        // Assert
        Assert.Empty(retained);
        Assert.Equal(count * 3, owner.Revision);
        Assert.Equal(count, owner.ReservationGeneration);
        Assert.DoesNotContain(ordinary.Reservations, value => value.IsLive);
        Assert.Empty(ordinary.History);
        Assert.Equal(count, ordinary.Authority.TerminalCount);
        Assert.Null(ordinary.Find(roots[0]));
        Assert.Equal(TypeIIRangeReservationState.Released, selected.Find(roots[0])!.State);
        Assert.Equal(TypeIIRangeReservationState.Released, selected.Find(roots[^1])!.State);
        Assert.Equal(facts[0].Metadata, selected.Find(roots[0])!.AuthorizedFact!.Metadata);
        Assert.Equal(facts[^1].Metadata, selected.Find(roots[^1])!.SettledFact!.Metadata);
        Assert.Equal(count * 3, facts.Count);
    }
}
