using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Content.Persistence;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Authorizers;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Handlers;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Services;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Handlers;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Badger.Tests.Features.MethodologyTemplates.Tests;

public sealed class TemplateApplicationAcceptedDestinationTests
{
    [Fact]
    public async Task ShouldCompleteParentGivenPreviouslyAcceptedRealRiskDestination()
    {
        // Arrange
        await using var fixture = new RiskDraftSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var template = Uuid.CreateVersion4();
        var draftId = Uuid.CreateVersion4();
        var actor = Uuid.CreateVersion4();
        await fixture.SeedProgramAsync(tenant, program, RbacIds.Member(tenant, actor));
        var sources = new EventStoreSourceFactResolver(fixture.Events);
        var line = new MethodologyTemplate(template);
        Assert.True(line.CreateLine("Firm methodology", "Published risk methodology", actor).IsSuccess);
        await fixture.Writer.SaveAsync(line, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var start = new StartMethodologyTemplateDraft(Uuid.CreateVersion4(), template, draftId);
        Assert.True((await new StartMethodologyTemplateDraftHandler(fixture.Executor, fixture.Reader, fixture.Content)
            .HandleAsync(MethodologyTemplateScenario.Context(start, actor), CancellationToken.None)).IsSuccess);
        var started = await FindAsync<MethodologyTemplateDraftStarted>(fixture, line.Stream);
        var openDraft = new OpenMethodologyTemplateDraft(template, draftId,
            NativeFactReference.Of(started.Stream, started.Event), started.ResourceOffset,
            Uuid.CreateVersion5(started.Event.Metadata.EventId, nameof(OpenMethodologyTemplateDraft)));
        Assert.True((await new OpenMethodologyTemplateDraftHandler(fixture.Executor, sources, fixture.Content)
            .HandleAsync(System(openDraft), CancellationToken.None)).IsSuccess);
        var draft = await fixture.Reader.HydrateAsync(new MethodologyTemplateDraft(template, draftId), TestContext.Current.CancellationToken);
        IReadOnlyList<MethodologyTemplateRecordContent> entries =
        [
            new("risk-entry", "risk", "Risk title", "Firm risk", [], Risk:
                new MethodologyTemplateRiskContent("RISK-01", "Risk title", "Risk scenario", "Risk effect", "Firm source")),
        ];
        var manifest = await fixture.Content.WriteJsonAsync(MethodologyTemplate.Realm, Uuid.CreateVersion4(),
            MethodologyTemplateDraft.EntriesSchema, entries, CancellationToken.None);
        Assert.True(draft.Revise(0, entries, manifest, actor).IsSuccess);
        Assert.True(draft.Review(1, Uuid.CreateVersion4(), true, "Reviewed").IsSuccess);
        Assert.True(draft.Approve(1, Uuid.CreateVersion4()).IsSuccess);
        await fixture.Writer.SaveAsync(draft, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var approved = await FindAsync<MethodologyTemplateDraftApproved>(fixture, draft.Stream);
        var publish = new PublishMethodologyTemplateVersion(template, draftId,
            NativeFactReference.Of(approved.Stream, approved.Event), approved.ResourceOffset,
            Uuid.CreateVersion5(approved.Event.Metadata.EventId, nameof(PublishMethodologyTemplateVersion)));
        Assert.True((await new PublishMethodologyTemplateVersionHandler(fixture.Executor, fixture.Reader, sources, fixture.Content)
            .HandleAsync(System(publish), CancellationToken.None)).IsSuccess);
        var publication = await FindAsync<MethodologyTemplateVersionPublishedV4>(fixture, line.Stream);
        var application = new ApplyMethodologyTemplateV4(Uuid.CreateVersion4(), tenant, program, template, 1);
        var authorization = new ApplyMethodologyTemplateV4Authorizer(new Membership(tenant, actor), new Permissions(), TimeProvider.System);
        var apply = new ApplyMethodologyTemplateV4Handler(fixture.Executor, fixture.Reader,
            new MethodologyTemplateLineReader(new EventStoreSnapshotReader(fixture.Events), fixture.Content),
            new ProgramApplicationAdmission(fixture.Reader, new ActiveTenant()), authorization);
        var appliedResult = await apply.HandleAsync(MethodologyTemplateScenario.Context(application, actor), CancellationToken.None);
        Assert.True(appliedResult.IsSuccess, appliedResult.Error?.Message);
        var parent = new TemplateApplication(tenant, program, template, true);
        var applied = await FindAsync<MethodologyTemplateAppliedV4>(fixture, parent.Stream);
        var appliedFact = Assert.IsType<MethodologyTemplateAppliedV4>(applied.Event);
        Assert.Equal(NativeFactReference.Of(publication.Stream, publication.Event), appliedFact.PublicationSource);
        Assert.Equal(manifest, appliedFact.EntriesContent);
        var open = new OpenTemplateVersionApplicationV4(tenant, program, template, 1,
            NativeFactReference.Of(applied.Stream, applied.Event), applied.ResourceOffset,
            Uuid.CreateVersion5(applied.Event.Metadata.EventId, nameof(OpenTemplateVersionApplicationV4)));
        Assert.True((await new OpenTemplateVersionApplicationV4Handler(fixture.Executor, sources, fixture.Content)
            .HandleAsync(System(open), CancellationToken.None)).IsSuccess);

        // The real risk handler commits the destination first, exercising entry realization's accepted-retry path.
        // This does not exercise dispatch through the request bus or proposal-base selection.
        var planned = MethodologyTemplateDestinationCommands.Create(tenant, program, entries[0], template, 1);
        Assert.True(planned.IsSuccess, planned.Error?.Message);
        var create = Assert.IsType<CreateRiskDraft>(planned.Value.Request);
        var created = await new CreateRiskDraftHandler(fixture.Operations()).HandleAsync(
            RiskDraftSourceFixture.Context(create, actor), CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);
        var destination = await FindAsync<RiskDraftCreated>(fixture, new RiskDraft(tenant, create.RiskId).Stream);
        var entry = new ApplyMethodologyTemplateEntry(tenant, program, template, 1, "risk-entry",
            NativeFactReference.Of(applied.Stream, applied.Event), applied.ResourceOffset,
            Uuid.CreateVersion5(applied.Event.Metadata.EventId, "apply-template-entry:risk-entry"));
        var entryHandler = new ApplyMethodologyTemplateEntryHandler(fixture.Executor, fixture.Reader, sources,
            fixture.Content, null!, null!, null!);
        var recorded = await entryHandler.HandleAsync(System(entry), CancellationToken.None);
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        var child = new TemplateVersionApplication(tenant, program, template, 1);
        var current = await fixture.Reader.HydrateAsync(child, TestContext.Current.CancellationToken);
        var outcome = current.OutcomeFor("risk-entry");
        Assert.NotNull(outcome);
        Assert.Equal("created", outcome.Outcome);
        Assert.Equal(create.RiskId, outcome.RecordId);
        Assert.Equal(NativeFactReference.Of(destination.Stream, destination.Event), outcome.DestinationSource);
        var riskFact = Assert.IsType<RiskDraftCreated>(destination.Event);
        Assert.Equal(RbacIds.Member(tenant, actor), riskFact.ActorMemberId);
        Assert.Equal(create.RiskId, riskFact.CreateRequestId);
        Assert.False((await fixture.Reader.HydrateAsync(new TemplateApplication(tenant, program, template, true), TestContext.Current.CancellationToken)).IsVersionCompleted);
        var completion = await FindAsync<TemplateVersionApplicationCompleted>(fixture, child.Stream);
        var complete = new RecordTemplateApplicationCompleted(tenant, program, template, 1,
            NativeFactReference.Of(completion.Stream, completion.Event), completion.ResourceOffset,
            Uuid.CreateVersion5(completion.Event.Metadata.EventId, nameof(RecordTemplateApplicationCompleted)));
        var handler = new RecordTemplateApplicationCompletedHandler(fixture.Executor, sources, fixture.Content,
            fixture.Reader, fixture.Events);

        // Act
        var result = await handler.HandleAsync(System(complete), CancellationToken.None);
        var repeated = await handler.HandleAsync(System(complete), CancellationToken.None);
        var closed = await fixture.Reader.HydrateAsync(new TemplateApplication(tenant, program, template, true), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.True(repeated.IsSuccess, repeated.Error?.Message);
        Assert.True(closed.IsVersionCompleted);
        Assert.Equal(1, closed.LastAppliedVersion);
        Assert.Equal(new TemplateApplicationOutcomeCounts(1, 0, 0), current.Counts);
        Assert.Equal(2UL, closed.Version);
    }

    static RequestContext<T> System<T>(T request) where T : IRequestBase => new(request, RequestActor.System);

    static async Task<DomainEventRecord> FindAsync<T>(RiskDraftSourceFixture fixture, EventStreamAddress stream)
        where T : DomainEvent
    {
        await foreach (var record in fixture.Events.ReadAsync(stream, 0))
            if (record.Event is T)
                return record;
        throw new InvalidOperationException($"A committed {typeof(T).Name} is required by this fixture.");
    }

    sealed class ActiveTenant : ITenantActivity
    {
        public ValueTask<bool> IsActiveAsync(Uuid tenantId, CancellationToken ct = default) => ValueTask.FromResult(true);
    }

    sealed class Membership(Uuid tenant, Uuid actor) : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(new TenantMembershipView(actor, tenant, "client_personnel", false));
        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) => ValueTask.FromResult(true);
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => throw new NotSupportedException();
    }

    sealed class Permissions : IAccessGrantRolePermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsRoleAsync(Uuid tenantId, Uuid userId, Uuid memberId, Uuid programId,
            Uuid roleId, string permission, CancellationToken ct = default) => ValueTask.FromResult(true);
    }
}
