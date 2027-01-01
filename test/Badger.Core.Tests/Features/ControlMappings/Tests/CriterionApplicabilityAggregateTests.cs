using Badger.Features.Proofs.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.Aggregates;
using Badger.Features.ControlMappings.Commands;
using Badger.Features.ControlMappings.History;
using Badger.Features.ControlMappings.Models;
using Badger.Features.ControlMappings.Rules;
using Badger.Features.ControlMappings.Services;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Projections;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using System.Collections;
using System.Reflection;
using System.Text.Json;
namespace Badger.Tests.Features.ControlMappings.Tests;

/// <summary>
///     The native applicability line aggregate itself: tuple identity and the exact append cut each prepared fact is bound to.
/// </summary>
public sealed class CriterionApplicabilityAggregateTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid EditionId = Uuid.CreateVersion4();
    static readonly Uuid ProposerId = Uuid.CreateVersion4();
    static readonly Uuid ReviewerId = Uuid.CreateVersion4();

    static CriterionApplicability NewOwner(string criterion = "CC6.2") =>
        new(TenantId, ProgramId, EditionId, criterion);

    static CriterionApplicabilityRules ProposedAndAccepted()
    {
        var rules = new CriterionApplicabilityRules(TenantId, ProgramId, EditionId, "CC6.2");
        var decisionId = Uuid.CreateVersion4();
        var proposer = ActorReference.ForMember(ProposerId, "Member");
        var reviewer = ActorReference.ForMember(ReviewerId, "Member");
        Assert.True(rules.Propose(MappingRuleFacts.Root(rules, decisionId, nameof(ProposeCriterionNotApplicable), 0, ProposerId),
            "No accounts are approved.", ProposerId, proposer, NativeFacts.Now).IsSuccess);
        Assert.True(rules.Review(MappingRuleFacts.Root(rules, Uuid.CreateVersion4(), nameof(ReviewCriterionApplicability), 1, ReviewerId),
            decisionId, "accept", "Supported.", ReviewerId, reviewer, NativeFacts.Now.AddMinutes(1), null).IsSuccess);
        return rules;
    }

    static async Task<(MappingLinePrepared Prepared, ImmutableContentRef First)> PrepareAsync(
        CriterionApplicability owner, CriterionApplicabilityRules replayed, object original, IImmutableContentStore content)
    {
        var rebound = MappingNativeSeeds.Rebind(original);
        replayed.Apply(rebound.Change);
        var (response, result) = rebound.Change is CriterionNotApplicableProposedChange proposed
            ? await NativeContent.FreezeAsync(content, TenantId, CriterionApplicability.RegistrationSchema,
                new CriterionApplicabilityRegistration(proposed.DecisionId, proposed.Revision, proposed.VersionNumber))
            : await NativeContent.FreezeUnitAsync(content, TenantId);
        var prepared = await MappingLineContent.PrepareJsonAsync(content, owner, rebound.Authored, rebound.Change,
            MappingLineContent.Current(replayed), MappingLineContent.Header(replayed), result, CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, TenantId.ToString(), response, CancellationToken.None);
        return (prepared, first);
    }

    [Fact]
    public void ShouldDeriveStableIdentityFromTheTupleGivenSameAndDifferentTuples()
    {
        // Arrange
        var same = NewOwner();
        var again = NewOwner();

        // Act
        var otherCriterion = NewOwner("CC6.1");
        var otherEdition = new CriterionApplicability(TenantId, ProgramId, Uuid.CreateVersion4(), "CC6.2");
        var otherProgram = new CriterionApplicability(TenantId, Uuid.CreateVersion4(), EditionId, "CC6.2");

        // Assert
        Assert.Equal(same.Id, again.Id);
        Assert.Equal(CriterionApplicability.IdentityOf(TenantId, ProgramId, EditionId, "CC6.2"), same.Id);
        Assert.Equal(TenantId.ToString(), same.Stream.Realm);
        Assert.Equal(4, new[] { same.Id, otherCriterion.Id, otherEdition.Id, otherProgram.Id }.Distinct().Count());
    }

    [Fact]
    public async Task ShouldRefuseSecondApplyAndKeepRevisionGivenPreparedFactAlreadyAppended()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var history = ProposedAndAccepted();
        var owner = NewOwner();
        var (prepared, first) = await PrepareAsync(owner, new CriterionApplicabilityRules(TenantId, ProgramId, EditionId,
            "CC6.2"), history.Changes[0], content);
        Assert.True(owner.Apply(prepared, first).IsSuccess);

        // Act
        var again = owner.Apply(prepared, first);

        // Assert
        Assert.False(again.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, again.Error!.Kind);
        Assert.Equal(1, owner.Revision);
    }

    [Fact]
    public async Task ShouldRefuseAppendAndKeepRevisionGivenFactPreparedAgainstALaterLineRevision()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var history = ProposedAndAccepted();
        var ahead = NewOwner();
        var aheadRules = new CriterionApplicabilityRules(TenantId, ProgramId, EditionId, "CC6.2");
        var proposal = await PrepareAsync(ahead, aheadRules, history.Changes[0], content);
        Assert.True(ahead.Apply(proposal.Prepared, proposal.First).IsSuccess);
        var review = await PrepareAsync(ahead, aheadRules, history.Changes[1], content);
        var behind = NewOwner();

        // Act
        var stale = behind.Apply(review.Prepared, review.First);

        // Assert
        Assert.False(stale.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, stale.Error!.Kind);
        Assert.Equal(0, behind.Revision);
        Assert.Null(behind.CurrentContent);
        Assert.True(ahead.Apply(review.Prepared, review.First).IsSuccess);
        Assert.Equal(2, ahead.Revision);
    }
}
