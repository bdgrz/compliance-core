using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.NativeOperations.Tests;

public sealed class NativeAcceptanceTests
{
    static readonly Uuid Logical = Uuid.Parse("00000000-0000-4000-8000-0000000000c1", CultureInfo.InvariantCulture);
    static readonly Uuid Other = Uuid.Parse("00000000-0000-4000-8000-0000000000c2", CultureInfo.InvariantCulture);
    static readonly EventStreamAddress Owner = new("tenant-a", "probes", "p1");
    static readonly ActorReference Actor = new("member", "m1", "Member One");
    static readonly ImmutableContentRef Response = new(Uuid.CreateVersion4(), new string('a', 64), 10,
        "application/json", FirstResponses.Schema);

    static OperationProvenance Provenance(Uuid logicalId, string kind = "Admit") => new(logicalId, logicalId, null,
        kind, Actor, Owner, "initial", 0, new string('d', 64), new DateTimeOffset(2026, 10, 23, 12, 0, 0, TimeSpan.Zero),
        Owner, Owner);

    [Fact]
    public void ShouldKeepTwoCommandKindsApartGivenOneLogicalIdAndASelectedKind()
    {
        // Arrange
        var start = new NativeAcceptance(Logical, "Start");
        var complete = new NativeAcceptance(Logical, "Complete");
        var facts = new[]
        {
            new ProbeAdmitted(Uuid.CreateVersion4(), "p", Provenance(Logical, "Start"), Response),
            new ProbeAdmitted(Uuid.CreateVersion4(), "p", Provenance(Logical, "Complete"), Response),
        };

        // Act
        foreach (var fact in facts)
        {
            start.Observe(fact);
            complete.Observe(fact);
        }

        // Assert
        Assert.Same(facts[0], start.SelectedFact);
        Assert.Same(facts[1], complete.SelectedFact);
        Assert.Equal(NativeAcceptanceDecision.Replayed, start.Decide(AcceptedOperationBinding.Of(Provenance(Logical, "Start"))));
        Assert.Equal(NativeAcceptanceDecision.Replayed, complete.Decide(AcceptedOperationBinding.Of(Provenance(Logical, "Complete"))));
    }

    [Fact]
    public void ShouldDecideFromProvenanceGivenAFactThatIsNotNative()
    {
        // Arrange
        var acceptance = new NativeAcceptance(Logical);
        var fact = new ProbeEdited(Uuid.CreateVersion4(), "edited");

        // Act
        acceptance.Observe(fact, Provenance(Logical));
        var same = acceptance.Decide(AcceptedOperationBinding.Of(Provenance(Logical)));
        var changed = acceptance.Decide(AcceptedOperationBinding.Of(Provenance(Logical, "Other")));

        // Assert
        Assert.Same(fact, acceptance.SelectedFact);
        Assert.Equal(NativeAcceptanceDecision.Replayed, same);
        Assert.Equal(NativeAcceptanceDecision.Conflict, changed);
    }

    [Fact]
    public void ShouldReplayGivenAcceptedFactWithEqualBinding()
    {
        // Arrange
        var acceptance = new NativeAcceptance(Logical);
        acceptance.Observe(new ProbeAdmitted(Uuid.CreateVersion4(), "p", Provenance(Logical), Response));

        // Act
        var decision = acceptance.Decide(AcceptedOperationBinding.Of(Provenance(Logical)));

        // Assert
        Assert.Equal(NativeAcceptanceDecision.Replayed, decision);
    }

    [Fact]
    public void ShouldReplayOriginalFactGivenOnlyActorDisplayChanged()
    {
        // Arrange
        var acceptance = new NativeAcceptance(Logical);
        var original = Provenance(Logical);
        acceptance.Observe(new ProbeAdmitted(Uuid.CreateVersion4(), "p", original, Response));
        var candidate = original with { Actor = Actor with { Display = "Updated profile label" } };

        // Act
        var decision = acceptance.Decide(AcceptedOperationBinding.Of(candidate));

        // Assert
        Assert.Equal(NativeAcceptanceDecision.Replayed, decision);
        Assert.Equal(Actor, acceptance.SelectedProvenance!.Actor);
    }

    [Theory]
    [InlineData("member", "other-member")]
    [InlineData("platform_operator", "m1")]
    public void ShouldConflictGivenActorIdentityChanged(string kind, string id)
    {
        // Arrange
        var acceptance = new NativeAcceptance(Logical);
        var original = Provenance(Logical);
        acceptance.Observe(new ProbeAdmitted(Uuid.CreateVersion4(), "p", original, Response));
        var candidate = original with { Actor = Actor with { Kind = kind, Id = id } };

        // Act
        var decision = acceptance.Decide(AcceptedOperationBinding.Of(candidate));

        // Assert
        Assert.Equal(NativeAcceptanceDecision.Conflict, decision);
    }

    [Fact]
    public void ShouldConflictGivenAcceptedFactWithChangedKind()
    {
        // Arrange
        var acceptance = new NativeAcceptance(Logical);
        acceptance.Observe(new ProbeAdmitted(Uuid.CreateVersion4(), "p", Provenance(Logical), Response));

        // Act
        var decision = acceptance.Decide(AcceptedOperationBinding.Of(Provenance(Logical, "Revise")));

        // Assert
        Assert.Equal(NativeAcceptanceDecision.Conflict, decision);
    }

    [Fact]
    public void ShouldIgnoreFactsGivenOtherLogicalIds()
    {
        // Arrange
        var acceptance = new NativeAcceptance(Logical);

        // Act
        acceptance.Observe(new ProbeAdmitted(Uuid.CreateVersion4(), "p", Provenance(Other), Response));

        // Assert
        Assert.Null(acceptance.SelectedFact);
        Assert.Equal(NativeAcceptanceDecision.None, acceptance.Decide(AcceptedOperationBinding.Of(Provenance(Logical))));
    }

    [Fact]
    public void ShouldThrowGivenSecondAcceptedFactForSelectedLogicalId()
    {
        // Arrange
        var acceptance = new NativeAcceptance(Logical);
        acceptance.Observe(new ProbeAdmitted(Uuid.CreateVersion4(), "p", Provenance(Logical), Response));

        // Act
        var failure = Record.Exception(() =>
            acceptance.Observe(new ProbeAdmitted(Uuid.CreateVersion4(), "q", Provenance(Logical), Response)));

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
    }
}
