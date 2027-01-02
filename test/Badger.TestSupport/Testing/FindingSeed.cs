using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.History;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Testing;

/// <summary>
///     Seeds findings and corrective actions as real native facts on their owners, with the frozen intents, content and
///     first responses the admission handlers would write, but without any authorization or process. A seeded action is
///     admitted and materialized; a seeded closure is accepted and closed in one step, as the closure process leaves it.
/// </summary>
static class FindingSeed
{
    public static async Task RaiseAsync(IServiceProvider provider, Uuid tenantId, Uuid programId, Uuid findingId,
        FindingSource source, string title, string description, string severity, string affectedScope, Uuid ownerMemberId,
        DateOnly dueOn, IReadOnlyList<FindingLink> links, ActorReference actor, DateTimeOffset at)
    {
        await using var scope = provider.CreateAsyncScope();
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var finding = new FindingAggregate(tenantId, programId, findingId, findingId);
        var operation = FindingContent.Provenance(findingId, "RaiseFinding", finding.Stream, actor, null,
            new string('a', 64), at);
        var linksReference = await FindingContent.WriteAsync(content, tenantId, FindingContent.LinksSchema, links,
            CancellationToken.None);
        var (response, result) = await FindingContent.FreezeAsync(content, tenantId, FindingContent.RegistrationSchema,
            new FindingRegistration(findingId, 1), CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, tenantId.ToString(), response);
        Assert.True(finding.Raise(operation, new FindingRaiseTerms(source, title, description, severity, affectedScope,
            ownerMemberId, dueOn, actor, at, "manual", null), linksReference, first, result, null).IsSuccess);
        await writer.SaveAsync(finding, new RequestDispatchContext(RequestActor.System));
    }

    /// <summary>Records a triage revision at the current revision of the finding.</summary>
    public static async Task ReviseAsync(IServiceProvider provider, Uuid tenantId, Uuid programId, Uuid findingId,
        string severity, Uuid ownerMemberId, string reason, ActorReference actor, DateTimeOffset at)
    {
        await using var scope = provider.CreateAsyncScope();
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var finding = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new FindingAggregate(tenantId, programId, findingId));
        var commandId = Uuid.CreateVersion4();
        var operation = FindingContent.Provenance(commandId, "ReviseFinding", finding.Stream, actor,
            (ulong)finding.Revision, new string("f"[0], 64), at);
        var (response, result) = await FindingContent.FreezeAsync(content, tenantId, UnitResult.Schema, new UnitResult(),
            CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, tenantId.ToString(), response);
        Assert.True(finding.Revise(operation, new FindingRevision(severity, ownerMemberId, finding.DueOn,
            finding.AffectedScope!, "Updated current finding state.", reason, actor, at), first, result).IsSuccess);
        await scope.ServiceProvider.GetRequiredService<IAggregateWriter>().SaveAsync(finding,
            new RequestDispatchContext(RequestActor.System));
    }

    /// <summary>Admits and materializes an action, and completes it when evidence is given.</summary>
    public static async Task AddActionAsync(IServiceProvider provider, Uuid tenantId, Uuid programId, Uuid findingId,
        Uuid actionId, string description, Uuid ownerMemberId, DateOnly dueOn, ActorReference actor, DateTimeOffset at,
        EvidenceReference? completionEvidence = null, Uuid? completedByMemberId = null)
    {
        await using var scope = provider.CreateAsyncScope();
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var context = new RequestDispatchContext(RequestActor.System);
        var finding = await reader.HydrateAsync(new FindingAggregate(tenantId, programId, findingId, actionId));
        var request = new AddCorrectiveAction(actionId, tenantId, programId, findingId, finding.Revision, description,
            ownerMemberId, dueOn);
        var operation = FindingContent.Provenance(actionId, "AddCorrectiveAction", finding.Stream, actor,
            (ulong)finding.Revision, new string('b', 64), at);
        var authored = await FindingContent.WriteAsync(content, tenantId, FindingContent.ActionAuthoredSchema, request,
            CancellationToken.None);
        var proofs = await RoutedFinding.EmptyProofsAsync(content, tenantId, actionId, CancellationToken.None);
        var intent = await FindingContent.WriteAsync(content, tenantId, ChildAdmissionIntent.Schema,
            new ChildAdmissionIntent(FindingContent.Header(operation, at), findingId, (ulong)finding.Generation,
                AdmittedChildKind.CorrectiveAction, actionId, authored, proofs, (ulong)finding.Revision + 1),
            CancellationToken.None);
        var ack = await FindingContent.AcceptedResponseAsync(content, tenantId, actionId, "/operations/{operation_id}", at,
            CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, tenantId.ToString(), ack);
        Assert.True(finding.AdmitAction(operation, intent, first).IsSuccess);
        await writer.SaveAsync(finding, context);

        var action = new CorrectiveAction(tenantId, programId, findingId, actionId, actionId);
        var view = new CorrectiveActionView(actionId, description, ownerMemberId, dueOn, FindingStates.Open, actor, at,
            Revision: 1);
        var actionContent = await FindingContent.WriteAsync(content, tenantId, FindingContent.ActionSchema, view,
            CancellationToken.None);
        var materialization = Provenances.Child(actionId, "MaterializeCorrectiveAction", intent, operation, action.Stream, at);
        Assert.True(action.Materialize(materialization, actionContent, intent).IsSuccess);
        if (completionEvidence is not null)
        {
            var completion = FindingContent.Provenance(Uuid.CreateVersion4(), "CompleteCorrectiveAction", action.Stream,
                ActorReference.ForMember(completedByMemberId ?? ownerMemberId, "Owner"), 1, new string('c', 64), at);
            var evidence = await FindingContent.WriteAsync(content, tenantId, FindingContent.EvidenceSchema,
                (IReadOnlyList<EvidenceReference>)[completionEvidence], CancellationToken.None);
            var completionView = await FindingContent.FreezeAsync(content, tenantId, FindingContent.ViewSchema, view,
                CancellationToken.None);
            var completionFirst = await FirstResponses.FreezeAsync(content, tenantId.ToString(), completionView.Response);
            Assert.True(action.Complete(completion, "Access removed.", evidence, completedByMemberId ?? ownerMemberId,
                ActorReference.ForMember(completedByMemberId ?? ownerMemberId, "Owner"), at, completionFirst,
                completionView.Result).IsSuccess);
        }

        await writer.SaveAsync(action, context);
    }

    /// <summary>Proposes, independently approves and closes the finding, then optionally reopens it.</summary>
    public static async Task CloseAsync(IServiceProvider provider, Uuid tenantId, Uuid programId, Uuid findingId,
        Uuid closureId, Uuid closerMemberId, EvidenceReference evidence, DateTimeOffset at, bool reopen = false)
    {
        await using var scope = provider.CreateAsyncScope();
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var finding = await reader.HydrateAsync(new FindingAggregate(tenantId, programId, findingId, closureId));
        await ReportTerminalOutcomesAsync(scope.ServiceProvider, finding, tenantId, programId, findingId, at);
        var history = await FindingHistory.ReadAsync(scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), finding);
        var actions = await FindingClosureProposalSources.WriteActionsAsync(content, finding, history, CancellationToken.None);
        var proposalId = Uuid.CreateVersion4();
        var terms = new FindingClosureTerms([new FindingClosureArtifactVersion(Uuid.Parse(evidence.Reference,
            System.Globalization.CultureInfo.InvariantCulture),
            new string('c', 64))], "Verified access is removed.", "Verified.");
        var proposing = FindingContent.Provenance(Uuid.CreateVersion4(), nameof(ProposeFindingClosure), finding.Stream,
            ActorReference.ForMember(finding.OwnerMemberId, "Owner"), (ulong)finding.Revision, new string('c', 64), at);
        var (proposalResponse, proposalResult) = await FindingContent.FreezeAsync(content, tenantId, UnitResult.Schema,
            new UnitResult(), CancellationToken.None);
        var proposed = finding.ProposeClosure(proposing, proposalId, 0, terms, actions,
            await FirstResponses.FreezeAsync(content, tenantId.ToString(), proposalResponse), proposalResult);
        Assert.True(proposed.IsSuccess, proposed.Error?.Message);
        var closer = ActorReference.ForMember(closerMemberId, "Reviewer");
        var operation = FindingContent.Provenance(closureId, nameof(ReviewFindingClosure), finding.Stream, closer,
            (ulong)finding.Revision, new string('d', 64), at);
        var review = new FindingClosureReviewBinding(proposalId, 1, closerMemberId, closer, at, null);
        var decision = new ClosureDecision(closureId, programId, terms.VerificationRationale, [evidence], terms.Rationale,
            closerMemberId, closer, at, null, NativeFactReference.Of(finding.Stream, finding.ClosureProposal!), review);
        var decisionReference = await FindingContent.WriteAsync(content, tenantId, FindingContent.DecisionSchema, decision,
            CancellationToken.None);
        var uses = await ImmutableSelectionManifests.WriteAsync<Badger.Features.SourceUse.Models.SourceUseRequirement>(content,
            tenantId.ToString(), Uuid.CreateVersion4(), Badger.Features.SourceUse.Models.SourceUseRequirement.Schema, [],
            SelectionOrder.CanonicalKey);
        var intent = await FindingContent.WriteAsync(content, tenantId, ClosureIntent.Schema, new ClosureIntent(
            FindingContent.Header(operation, at), ClosureParentKind.Finding, findingId, (ulong)finding.Generation,
            actions, decisionReference, uses, null), CancellationToken.None);
        var ack = await FindingContent.AcceptedResponseAsync(content, tenantId, closureId, "/operations/{operation_id}", at,
            CancellationToken.None);
        var accepted = finding.ReviewClosure(operation, proposalId, 1, true, null, null, intent,
            await FirstResponses.FreezeAsync(content, tenantId.ToString(), ack), null);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        var closureView = new FindingClosureView(closureId, decision.VerificationRationale, [evidence], decision.Rationale,
            closerMemberId, closer, at, null);
        var closureContent = await FindingContent.WriteAsync(content, tenantId, FindingContent.ClosureSchema, closureView,
            CancellationToken.None);
        var proofs = await FindingContent.WriteAsync(content, tenantId, FindingContent.ProofsSchema,
            (IReadOnlyList<ClosureActionProof>)[], CancellationToken.None);
        var result = await FindingContent.WriteAsync(content, tenantId, "mutation-result-content.v1",
            new MutationResultContent(FindingContent.ViewSchema, new StandardResponseBody(closureContent)),
            CancellationToken.None);
        var closed = Provenances.Child(Uuid.CreateVersion4(), "CompleteFindingClosure", intent, operation, finding.Stream, at, finding.PendingClosure!.Metadata.EventId);
        Assert.True(finding.CompleteClosure(closed, closureContent, proofs, intent, result).IsSuccess);
        if (reopen)
        {
            var reopening = FindingContent.Provenance(Uuid.CreateVersion4(), "ReopenFinding", finding.Stream, closer,
                (ulong)finding.Revision, new string('e', 64), at);
            var reopenFirst = await FirstResponses.FreezeAsync(content, tenantId.ToString(), FindingContent.OkResponse(
                FindingContent.ViewSchema, closureContent));
            Assert.True(finding.Reopen(reopening, "More accounts found.", closer, at, reopenFirst, result).IsSuccess);
        }

        await writer.SaveAsync(finding, new RequestDispatchContext(RequestActor.System));
    }

    static async Task ReportTerminalOutcomesAsync(IServiceProvider services, FindingAggregate finding,
        Uuid tenantId, Uuid programId, Uuid findingId, DateTimeOffset at)
    {
        var events = services.GetRequiredService<IDomainEventReader>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var writer = services.GetRequiredService<IAggregateWriter>();
        var resolver = new EventStoreSourceFactResolver(events);
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString(),
                           CorrectiveAction.Area), EventCursor.Start, CancellationToken.None))
        {
            var terminal = record.Event switch
            {
                CorrectiveActionCompletedV2 completed when completed.ProgramId == programId && completed.FindingId == findingId =>
                    (completed.ActionId, Outcome: "completed"),
                CorrectiveActionCancelled cancelled when cancelled.ProgramId == programId && cancelled.FindingId == findingId =>
                    (cancelled.ActionId, Outcome: "cancelled"),
                _ => (ActionId: Uuid.Empty, Outcome: string.Empty),
            };
            if (terminal.ActionId == Uuid.Empty)
                continue;
            var source = NativeFactReference.Of(record.Stream, record.Event);
            ImmutableContentRef required;
            if (terminal.Outcome == "completed")
            {
                var (proof, _, _) = await SourceFactProofs.BuildAsync<CorrectiveActionCompletedV2>(resolver, content,
                    tenantId.ToString(), source, record.ResourceOffset);
                required = proof.RequiredFacts;
            }
            else
            {
                var (proof, _, _) = await SourceFactProofs.BuildAsync<CorrectiveActionCancelled>(resolver, content,
                    tenantId.ToString(), source, record.ResourceOffset);
                required = proof.RequiredFacts;
            }
            var command = new RecordCorrectiveActionOutcome(Uuid.CreateVersion5(source.EventId,
                nameof(RecordCorrectiveActionOutcome)), tenantId, programId, findingId, terminal.ActionId,
                terminal.Outcome, source, record.ResourceOffset);
            var operation = FindingContent.Provenance(command.CommandId, nameof(RecordCorrectiveActionOutcome),
                finding.Stream, ActorReference.ForSystemProcess("report_corrective_action_outcome", "Report corrective action outcome"),
                null, FindingCommands.Digest(command), at) with
            { FirstOwner = finding.Stream, CausationEventId = source.EventId };
            var reported = finding.RecordActionOutcome(operation, terminal.ActionId, terminal.Outcome, source, required);
            Assert.True(reported.IsSuccess, reported.Error?.Message);
            await writer.SaveAsync(finding, new RequestDispatchContext(RequestActor.System));
        }
    }

    static class Provenances
    {
        public static OperationProvenance Child(Uuid commandId, string kind, ImmutableContentRef _,
            OperationProvenance root, EventStreamAddress owner, DateTimeOffset at, Uuid? cause = null) => new(commandId, root.RootOperationId,
            cause, kind, root.Actor, owner, root.Episode, root.OriginalExpectedRevision, root.AuthoredIntentSha256, at, owner,
            owner);
    }
}
