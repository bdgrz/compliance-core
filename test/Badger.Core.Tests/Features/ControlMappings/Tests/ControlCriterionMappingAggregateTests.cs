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
///     The native line aggregate itself: tuple identity and the exact append cut each prepared fact is bound to.
/// </summary>
public sealed class ControlCriterionMappingAggregateTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid ControlId = Uuid.CreateVersion4();
    static readonly Uuid EditionId = Uuid.CreateVersion4();
    static readonly Uuid AuthorId = Uuid.CreateVersion4();
    static readonly Uuid ReviewerId = Uuid.CreateVersion4();

    static ControlCriterionMapping NewOwner(string criterion = "CC6.1") =>
        new(TenantId, ProgramId, ControlId, EditionId, criterion);

    static ControlCriterionMappingRules ProposedAndAccepted()
    {
        var rules = new ControlCriterionMappingRules(TenantId, ProgramId, ControlId, EditionId, "CC6.1");
        var mappingId = Uuid.CreateVersion4();
        Assert.True(rules.Propose(MappingRuleFacts.Root(rules, mappingId, nameof(ProposeControlCriterionMapping), 0, AuthorId),
            Uuid.CreateVersion4(), "criterion", "Restricts access", "All production systems", AuthorId, "Author",
            NativeFacts.Now).IsSuccess);
        Assert.True(rules.Review(MappingRuleFacts.Root(rules, Uuid.CreateVersion4(), nameof(ReviewControlCriterionMapping), 1, ReviewerId),
            mappingId, "accept", "Fits", ReviewerId, "Reviewer", NativeFacts.Now.AddMinutes(2), null).IsSuccess);
        return rules;
    }

    static async Task<(MappingLinePrepared Prepared, ImmutableContentRef First)> PrepareAsync(
        ControlCriterionMapping owner, ControlCriterionMappingRules replayed, object original, IImmutableContentStore content)
    {
        var rebound = MappingNativeSeeds.Rebind(original);
        replayed.Apply(rebound.Change);
        var (response, result) = rebound.Change is ControlCriterionMappingProposedChange proposed
            ? await NativeContent.FreezeAsync(content, TenantId, ControlCriterionMapping.RegistrationSchema,
                new ControlCriterionMappingRegistration(proposed.MappingId, proposed.Revision, proposed.VersionNumber))
            : await NativeContent.FreezeUnitAsync(content, TenantId, TestContext.Current.CancellationToken);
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
        var otherCriterion = NewOwner("CC6.2");
        var otherControl = new ControlCriterionMapping(TenantId, ProgramId, Uuid.CreateVersion4(), EditionId, "CC6.1");
        var otherEdition = new ControlCriterionMapping(TenantId, ProgramId, ControlId, Uuid.CreateVersion4(), "CC6.1");
        var otherProgram = new ControlCriterionMapping(TenantId, Uuid.CreateVersion4(), ControlId, EditionId, "CC6.1");

        // Assert
        Assert.Equal(same.Id, again.Id);
        Assert.Equal(ControlCriterionMapping.IdentityOf(TenantId, ProgramId, ControlId, EditionId, "CC6.1"), same.Id);
        Assert.Equal(TenantId.ToString(), same.Stream.Realm);
        Assert.Equal(5, new[] { same.Id, otherCriterion.Id, otherControl.Id, otherEdition.Id, otherProgram.Id }
            .Distinct().Count());
    }

    [Fact]
    public async Task ShouldRefuseSecondApplyAndKeepRevisionGivenPreparedFactAlreadyAppended()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var history = ProposedAndAccepted();
        var owner = NewOwner();
        var (prepared, first) = await PrepareAsync(owner, new ControlCriterionMappingRules(TenantId, ProgramId, ControlId,
            EditionId, "CC6.1"), history.Changes[0], content);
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
        var aheadRules = new ControlCriterionMappingRules(TenantId, ProgramId, ControlId, EditionId, "CC6.1");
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

    [Fact]
    public async Task ShouldRefuseReviewWithoutFactGivenProposerReviewsWithoutWaiver()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var history = ProposedAndAccepted();
        var rules = new ControlCriterionMappingRules(TenantId, ProgramId, ControlId, EditionId, "CC6.1");
        var owner = await PendingOwnerAsync(rules, history.Changes[0], content);
        var independent = (ControlCriterionMappingReviewedChange)history.Changes[1];
        var (prepared, first) = await PrepareAsync(owner, rules, independent with { ActorMemberId = AuthorId }, content);

        // Act
        var result = owner.Apply(prepared, first);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal("A review does not resolve its exact independent pending proposal.", result.Error.Message);
        Assert.Empty(new AggregateScenario<ControlCriterionMapping>(owner).PendingEvents);
        Assert.Equal(1, owner.Revision);
        Assert.NotNull(owner.Header.Pending);
        Assert.Null(owner.Header.Active);
    }

    [Fact]
    public async Task ShouldRefuseProposalWithoutFactGivenAnotherProposalIsPending()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var original = (ControlCriterionMappingProposedChange)ProposedAndAccepted().Changes[0];
        var rules = new ControlCriterionMappingRules(TenantId, ProgramId, ControlId, EditionId, "CC6.1");
        var owner = await PendingOwnerAsync(rules, original, content);
        var secondId = Uuid.CreateVersion4();
        var second = MappingNativeSeeds.Rebind(original with
        {
            MappingId = secondId,
            Revision = 2,
            VersionNumber = 2,
            Operation = MappingRuleFacts.Root(rules, secondId, nameof(ProposeControlCriterionMapping), 1, AuthorId),
        });
        var header = owner.Header with
        {
            Revision = 2,
            VersionCount = 2,
            Pending = new MappingLineSlot(secondId, 2, AuthorId),
        };
        var (response, operationResult) = await NativeContent.FreezeAsync(content, TenantId,
            ControlCriterionMapping.RegistrationSchema, new ControlCriterionMappingRegistration(secondId, 2, 2), TestContext.Current.CancellationToken);
        var prepared = await MappingLineContent.PrepareJsonAsync(content, owner, second.Authored, second.Change,
            MappingLineContent.Current(rules), header, operationResult, CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, TenantId.ToString(), response, CancellationToken.None);

        // Act
        var result = owner.Apply(prepared, first);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal("A proposal does not follow its resolved line.", result.Error.Message);
        Assert.Empty(new AggregateScenario<ControlCriterionMapping>(owner).PendingEvents);
        Assert.Equal(1, owner.Revision);
        Assert.Equal(original.MappingId, owner.Header.Pending!.ProposalId);
    }

    [Fact]
    public async Task ShouldRefuseReviewWithoutFactGivenAnotherProposalVersion()
    {
        // Arrange
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var history = ProposedAndAccepted();
        var rules = new ControlCriterionMappingRules(TenantId, ProgramId, ControlId, EditionId, "CC6.1");
        var owner = await PendingOwnerAsync(rules, history.Changes[0], content);
        var exact = MappingNativeSeeds.Rebind(history.Changes[1]);
        rules.Apply(exact.Change);
        var (response, operationResult) = await NativeContent.FreezeUnitAsync(content, TenantId, TestContext.Current.CancellationToken);
        var prepared = await MappingLineContent.PrepareJsonAsync(content, owner, exact.Authored,
            (ControlCriterionMappingReviewedChange)exact.Change with { VersionNumber = 2 }, MappingLineContent.Current(rules),
            MappingLineContent.Header(rules), operationResult, CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, TenantId.ToString(), response, CancellationToken.None);

        // Act
        var result = owner.Apply(prepared, first);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal("A review does not resolve its exact independent pending proposal.", result.Error.Message);
        Assert.Empty(new AggregateScenario<ControlCriterionMapping>(owner).PendingEvents);
        Assert.Equal(1, owner.Revision);
    }

    static async Task<ControlCriterionMapping> PendingOwnerAsync(ControlCriterionMappingRules rules, object proposal,
        IImmutableContentStore content)
    {
        var proposing = NewOwner();
        var (prepared, first) = await PrepareAsync(proposing, rules, proposal, content);
        Assert.True(proposing.Apply(prepared, first).IsSuccess);
        return NativeFacts.Replay(NewOwner(), NativeFacts.Raised(proposing));
    }
}
