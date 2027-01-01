using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.SourceUse.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Services;

/// <summary>
///     Builds the grant manifests the authorize and complete receivers carry. Each manifest lists the exact native
///     facts the owners hold, in the canonical stream key order of the frozen manifests, and is read from the owners
///     rather than from the process record, so a crash between receivers never loses what an earlier one produced. The
///     content is keyed by the root admission, so every step that needs it writes the identical bytes to the identical
///     id.
/// </summary>
static class EngagementAcceptanceProofs
{
    /// <summary>The exact grants that hold every required source use and the service epoch.</summary>
    public static Task<ImmutableContentRef> SourceUsesAsync(IAggregateReader reader, IImmutableContentStore content,
        NativeFactReference root, EngagementIndependenceIntent intent, Uuid operationId,
        IReadOnlyList<SourceUseRequirement> requirements, CancellationToken ct) =>
        ManifestAsync(content, root, intent, "engagement-independence-source-use-proofs",
            async () =>
            {
                var tenantId = EngagementIndependenceIntent.TenantOf(intent.Header);
                var proofs = new List<NativeFactReference>(requirements.Count);
                foreach (var requirement in requirements)
                {
                    var key = EngagementAcceptanceEffects.UseKey(operationId, root.Stream, requirement.SourceOwner);
                    var owner = await EngagementUseOwners.HydrateAsync(reader, requirement.SourceOwner, intent.Header,
                        tenantId, key, ct).ConfigureAwait(false) ?? throw new SourceFactVerificationException(
                        "A required source use names an unknown owner.");
                    proofs.Add(owner.Uses.GrantOf(key)?.GrantEvent ?? throw new SourceFactVerificationException(
                        $"{requirement.SourceOwner.Area} has not produced its grant yet."));
                }

                return proofs;
            }, ct);

    /// <summary>The exact grants that reserve every practice subject.</summary>
    public static Task<ImmutableContentRef> ReservationsAsync(IAggregateReader reader, IImmutableContentStore content,
        NativeFactReference root, EngagementIndependenceIntent intent, Uuid operationId,
        IReadOnlyList<PracticeSubjectIntent> subjects, CancellationToken ct) =>
        ManifestAsync(content, root, intent, "engagement-independence-reservation-proofs",
            async () =>
            {
                var tenantId = EngagementIndependenceIntent.TenantOf(intent.Header);
                var proofs = new List<NativeFactReference>(subjects.Count);
                foreach (var subject in subjects)
                {
                    var owner = await reader.HydrateAsync(new PracticeIndependenceCommitment(tenantId, subject.Kind,
                        subject.SubjectId).ForSourceUse(candidate => EngagementAcceptanceEffects.UseKey(operationId, root.Stream, candidate.Stream)), ct).ConfigureAwait(false);
                    var key = EngagementAcceptanceEffects.UseKey(operationId, root.Stream, owner.Stream);
                    proofs.Add(owner.Uses.GrantOf(key)?.GrantEvent ?? throw new SourceFactVerificationException(
                        $"The reservation of {subject.Key} has not been produced yet."));
                }

                return proofs;
            }, ct);

    /// <summary>The exact permanent commitment of every practice subject.</summary>
    public static Task<ImmutableContentRef> CommitmentsAsync(IAggregateReader reader, IImmutableContentStore content,
        NativeFactReference root, EngagementIndependenceIntent intent, Uuid operationId,
        IReadOnlyList<PracticeSubjectIntent> subjects, CancellationToken ct) =>
        ManifestAsync(content, root, intent, "engagement-independence-commitment-proofs",
            async () =>
            {
                var tenantId = EngagementIndependenceIntent.TenantOf(intent.Header);
                var proofs = new List<NativeFactReference>(subjects.Count);
                foreach (var subject in subjects)
                {
                    var key = EngagementAcceptanceEffects.UseKey(operationId, root.Stream, subject.Stream);
                    var owner = await reader.HydrateAsync(new PracticeIndependenceCommitment(tenantId, subject.Kind,
                        subject.SubjectId, selectedReservation: key), ct).ConfigureAwait(false);
                    proofs.Add(owner.CommitmentOf(key) is { } committed
                        ? NativeFactReference.Of(owner.Stream, committed)
                        : throw new SourceFactVerificationException(
                            $"The commitment of {subject.Key} has not been produced yet."));
                }

                return proofs;
            }, ct);

    static async Task<ImmutableContentRef> ManifestAsync(IImmutableContentStore content, NativeFactReference root,
        EngagementIndependenceIntent intent, string schema, Func<Task<List<NativeFactReference>>> build,
        CancellationToken ct)
    {
        var proofs = await build().ConfigureAwait(false);
        return await content.WriteJsonAsync(IndependenceContent.Realm(EngagementIndependenceIntent.TenantOf(intent.Header)),
            Uuid.CreateVersion5(root.EventId, schema), EngagementIndependenceIntent.ProofSchema, proofs.ToArray(), ct)
            .ConfigureAwait(false);
    }
}
