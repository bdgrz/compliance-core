using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Processes;
using Bdgrz.Compliance.Features.AccessControl.Readers;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Content.Contracts;
using Bdgrz.Compliance.Features.Content.Services;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Evidence.Rules;
using Bdgrz.Compliance.Features.Examinations.Contracts;
using Bdgrz.Compliance.Features.Examinations.History;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.Contracts;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Operations.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.History;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.Snapshots.Projections;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.UserIdentities.Models;
using Bdgrz.Compliance.Features.UserIdentities.Processes;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.Examinations.Aggregates;
using Bdgrz.Compliance.Features.Proofs.Models;
using Bdgrz.Compliance.Features.Remediation.Aggregates;
using Bdgrz.Compliance.Features.Remediation.Events;
using Bdgrz.Compliance.Features.Retention.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Content.Persistence;
namespace Bdgrz.Compliance.Features.Examinations.Models;

/// <summary>
///     Captures each program finding and its exact remediation history at the Type I cutoff from the finding owner and
///     the owner of each admitted corrective action. A fact belongs to the baseline only when both its business
///     decision time and its envelope time are inside the cutoff, and the finding facts must form a complete prefix.
/// </summary>
public sealed class FindingTypeIBaselineSourceContributor(
    IDomainEventReader events, IAggregateReader aggregates, IImmutableContentStore contentStore) : ITypeIBaselineSourceContributor
{
    const string DigestDomain = "bdgrz.snapshot.source.finding.v1\0";

    public string Family => "findings";

    public ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(
        ExaminationEngagementView engagement, CancellationToken ct) =>
        ReadAsync(engagement, new TypeIBaselineSourceReadContext(Uuid.Empty, []), ct);

    public async ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(
        ExaminationEngagementView engagement, TypeIBaselineSourceReadContext context,
        CancellationToken ct)
    {
        try
        {
            return await ReadCoreAsync(engagement, context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<TypeIBaselineSourceContribution>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The finding's exact immutable source bytes cannot be verified.", exception is ImmutableContentUnavailableException));
        }
    }

    async ValueTask<Result<TypeIBaselineSourceContribution>> ReadCoreAsync(ExaminationEngagementView engagement,
        TypeIBaselineSourceReadContext context, CancellationToken ct)
    {
        if (engagement is null || context?.PreviouslyCapturedSources is null ||
            engagement.TenantId == Uuid.Empty || engagement.ProgramId == Uuid.Empty ||
            engagement.PeriodStart == default)
            return Result<TypeIBaselineSourceContribution>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "A finding baseline read requires its engagement and source context."));

        var through = context.RecordedThrough ?? new DateTimeOffset(engagement.PeriodStart.ToDateTime(TimeOnly.MaxValue,
            DateTimeKind.Utc));
        var ids = new SortedSet<Uuid>(Comparer<Uuid>.Create(static (left, right) =>
            string.CompareOrdinal(left.ToString(), right.ToString())));
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(engagement.TenantId.ToString(),
                           FindingAggregate.Area), EventCursor.Start, ct).ConfigureAwait(false))
            if (!record.Event.Metadata.IsAudit && record.Event is FindingRaisedV2 raised &&
                raised.TenantId == engagement.TenantId && raised.ProgramId == engagement.ProgramId)
                ids.Add(raised.FindingId);

        var sources = new List<TypeIBaselineSourceReference>();
        foreach (var findingId in ids)
        {
            var finding = await aggregates.HydrateAsync(new FindingAggregate(engagement.TenantId, engagement.ProgramId,
                findingId), ct).ConfigureAwait(false);
            var source = await FindingHistory.ReadAsync(events, finding, ct).ConfigureAwait(false);
            var history = new List<FindingTypeIBaselineSourceEvent>();
            long asOfRevision = 0;
            var complete = true;
            foreach (var fact in source.Facts)
            {
                if (!(context.RecordedThrough is null ? InsideCutoff(fact, through) :
                    await context.IncludesAsync(finding.Stream, fact, ct).ConfigureAwait(false)))
                {
                    complete = false;
                    continue;
                }

                if (!complete)
                    return InvalidHistory("The Type I finding history is not a complete prefix.");
                history.Add(await CaptureAsync(engagement.TenantId, fact, ct).ConfigureAwait(false));
                asOfRevision = RevisionOf(fact);
            }

            if (asOfRevision == 0)
                continue;
            foreach (var admitted in source.Admitted)
            {
                var action = await aggregates.HydrateAsync(new CorrectiveAction(engagement.TenantId,
                    engagement.ProgramId, findingId, admitted.Operation.LogicalId), ct).ConfigureAwait(false);
                // The action facts are part of the finding's remediation history from the admission on.
                if (!(context.RecordedThrough is null ? InsideCutoff(admitted, through) :
                    await context.IncludesAsync(finding.Stream, admitted, ct).ConfigureAwait(false)))
                    continue;
                foreach (var fact in await ActionFactsAsync(action, ct).ConfigureAwait(false))
                    if (context.RecordedThrough is null ? InsideCutoff(fact, through) :
                        await context.IncludesAsync(action.Stream, fact, ct).ConfigureAwait(false))
                        history.Add(await CaptureAsync(engagement.TenantId, fact, ct).ConfigureAwait(false));
            }

            try
            {
                var content = new FindingTypeIBaselineSourceContent(engagement.PeriodStart, engagement.TenantId,
                    engagement.ProgramId, findingId, asOfRevision, Array.AsReadOnly(history.ToArray()));
                sources.Add(new TypeIBaselineSourceReference("finding", findingId,
                    Uuid.CreateVersion5(findingId, $"finding_v1:{asOfRevision}"), asOfRevision, Digest(content)));
            }
            catch (Exception exception) when (exception is ArgumentException or JsonException or
                InvalidOperationException or NotSupportedException)
            {
                return InvalidHistory("A finding fact could not be captured.");
            }
        }

        return Result<TypeIBaselineSourceContribution>.Success(
            new TypeIBaselineSourceContribution(Family, sources.AsReadOnly(), [], []));
    }

    async Task<DomainEvent[]> ActionFactsAsync(CorrectiveAction action, CancellationToken ct)
    {
        var facts = await NativeOwnerHistory.ReadAsync<DomainEvent>(events, action, ct).ConfigureAwait(false);
        return facts.Where(static fact => fact is CorrectiveActionAddedV2 or CorrectiveActionChanged or
            CorrectiveActionCompletedV2 or CorrectiveActionCancelled).ToArray();
    }

    static bool InsideCutoff(DomainEvent fact, DateTimeOffset through) =>
        fact is INativeOperationFact native && native.Operation.AcceptedAt <= through &&
        fact.Metadata.OccurredOn <= through;

    static long RevisionOf(DomainEvent fact) => fact switch
    {
        FindingRaisedV2 ev => ev.Revision,
        FindingRevisedV2 ev => ev.Revision,
        FindingAnalysisRevised ev => ev.Revision,
        FindingClosureProposed ev => ev.Revision,
        FindingClosureWithdrawn ev => ev.Revision,
        FindingClosureReturned ev => ev.Revision,
        CorrectiveActionAdmitted ev => ev.Revision,
        FindingAcceptanceLinkedV2 ev => ev.Revision,
        FindingClosureAccepted ev => ev.Revision,
        FindingClosedV2 ev => ev.Revision,
        FindingClosureCanceled ev => ev.Revision,
        FindingReopenedV2 ev => ev.Revision,
        CorrectiveActionAddedV2 ev => ev.Revision,
        CorrectiveActionCompletedV2 ev => ev.Revision,
        CorrectiveActionCancelled ev => ev.Revision,
        CorrectiveActionChanged ev => ev.Revision,
        FindingCorrectiveActionResolved ev => ev.Revision,
        _ => throw new InvalidOperationException($"{fact.GetType().Name} is not a remediation fact."),
    };

    async ValueTask<FindingTypeIBaselineSourceEvent> CaptureAsync(Uuid tenant, DomainEvent fact, CancellationToken ct)
    {
        var references = new List<ImmutableContentRef>();
        void Add(ImmutableContentRef? reference, bool required = true)
        {
            if (reference is null)
            {
                if (required)
                    throw new ImmutableContentIntegrityException("A selected finding source has no exact required business content reference.");
                return;
            }
            references.Add(reference);
        }
        ImmutableContentRef? intent = null;
        switch (fact)
        {
            case FindingRaisedV2 value:
                Add(value.LinksManifest);
                break;
            case FindingClosureProposed value:
                Add(value.ActionsReliedOn.Content);
                break;
            case CorrectiveActionAdmitted value:
                Add(intent = value.Intent);
                Add(value.SourceProofs, false);
                break;
            case CorrectiveActionAddedV2 value:
                Add(value.ActionContent);
                Add(intent = value.Intent);
                break;
            case CorrectiveActionCompletedV2 value:
                Add(value.EvidenceManifest);
                break;
            case CorrectiveActionCancelled:
            case CorrectiveActionChanged:
                break;
            case FindingCorrectiveActionResolved value:
                Add(value.SourceProof);
                break;
            case FindingAcceptanceLinkedV2 value:
                Add(value.AcceptanceContent);
                break;
            case FindingClosureAccepted value:
                Add(intent = value.Intent);
                Add(value.SourceProofs, false);
                break;
            case FindingClosedV2 value:
                Add(value.ClosureContent);
                Add(value.ActionCompletionProofs);
                Add(intent = value.Intent);
                break;
            case FindingClosureCanceled value:
                Add(intent = value.Intent);
                Add(value.SourceProofs, false);
                break;
        }
        if (intent is { Schema: ChildAdmissionIntent.Schema })
        {
            var child = await contentStore.ReadJsonAsync<ChildAdmissionIntent>(tenant.ToString(), intent, ct).ConfigureAwait(false);
            if (child.SelectedSourceProofs is null)
                throw new ImmutableContentIntegrityException("The selected child admission has no complete source-proof manifest.");
            Add(child.CanonicalAuthoredContent);
            Add(child.SelectedSourceProofs.Content);
        }
        else if (intent is { Schema: ClosureIntent.Schema })
        {
            var closure = await contentStore.ReadJsonAsync<ClosureIntent>(tenant.ToString(), intent, ct).ConfigureAwait(false);
            if (closure.AdmittedChildren is null || closure.SourceUses is null)
                throw new ImmutableContentIntegrityException("The selected closure has no complete admitted-child and source-use manifests.");
            Add(closure.AdmittedChildren.Content);
            Add(closure.AuthoredDecision);
            Add(closure.SourceUses.Content);
            Add(closure.WaiverProof, false);
        }
        else if (intent is not null)
            throw new ImmutableContentIntegrityException("The selected finding source names another immutable intent schema.");
        var blobs = new List<SnapshotSourceContentBlob>();
        foreach (var reference in references.Distinct())
            blobs.Add(new(reference, (await contentStore.ReadVerifiedAsync(tenant.ToString(), reference, ct)
                .ConfigureAwait(false)).ToArray()));
        return Capture(fact) with { ContentBlobs = blobs };
    }

    static FindingTypeIBaselineSourceEvent Capture(DomainEvent fact)
    {
        var metadata = fact.Metadata;
        var info = ComplianceCoreJsonMetadata.Default.GetTypeInfo(fact.GetType())
            ?? throw new JsonException("The remediation fact has no registered serializer.");
        return new FindingTypeIBaselineSourceEvent(metadata.EventId, metadata.AggregateVersion, RevisionOf(fact),
            metadata.OccurredOn, KindOf(fact), JsonSerializer.SerializeToElement(fact, info));
    }

    static string KindOf(DomainEvent fact) => fact switch
    {
        FindingRaisedV2 => "finding_raised",
        FindingRevisedV2 => "finding_revised",
        FindingAnalysisRevised => "finding_analysis_revised",
        FindingClosureProposed => "finding_closure_proposed",
        FindingClosureWithdrawn => "finding_closure_withdrawn",
        FindingClosureReturned => "finding_closure_returned",
        CorrectiveActionAdmitted => "corrective_action_admitted",
        FindingAcceptanceLinkedV2 => "finding_acceptance_linked",
        FindingClosureAccepted => "finding_closure_accepted",
        FindingClosedV2 => "finding_closed",
        FindingClosureCanceled => "finding_closure_canceled",
        FindingReopenedV2 => "finding_reopened",
        CorrectiveActionAddedV2 => "corrective_action_added",
        CorrectiveActionCompletedV2 => "corrective_action_completed",
        CorrectiveActionCancelled => "corrective_action_cancelled",
        CorrectiveActionChanged => "corrective_action_changed",
        FindingCorrectiveActionResolved => "finding_corrective_action_resolved",
        _ => throw new JsonException("The remediation stream contains an unknown event."),
    };

    static string Digest(FindingTypeIBaselineSourceContent content)
    {
        var element = JsonSerializer.SerializeToElement(content,
            ComplianceCoreJsonContext.Default.FindingTypeIBaselineSourceContent);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream,
                   SnapshotContentIdentity.CanonicalWriterOptions))
            SnapshotContentIdentity.WriteCanonical(writer, element);
        var domain = Encoding.UTF8.GetBytes(DigestDomain);
        var bytes = stream.ToArray();
        var material = new byte[domain.Length + bytes.Length];
        domain.CopyTo(material, 0);
        bytes.CopyTo(material, domain.Length);
        var digest = Convert.ToHexStringLower(SnapshotSourceCapture.HashData(material));
        SnapshotSourceCapture.Finding(digest, material, content.History.SelectMany(item => item.ContentBlobs ?? []).ToArray());
        return digest;
    }

    static Result<TypeIBaselineSourceContribution> InvalidHistory(string message) =>
        Result<TypeIBaselineSourceContribution>.Failure(new RequestError(RequestErrorKind.Conflict, message));
}
