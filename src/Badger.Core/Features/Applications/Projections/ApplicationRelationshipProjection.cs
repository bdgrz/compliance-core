using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Applications.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Projections;

sealed record ActorVisibleApplicationRelationships(long Revision,
    IReadOnlyList<ApplicationRelationshipView> ActiveItems, string Fingerprint);

sealed record ActorVisibleApplicationRelationshipPreview(
    IReadOnlyList<ApplicationRelationshipView> Items, bool HasMore);

static class ApplicationRelationshipProjection
{
    const int MaximumPreviewItems = 200;

    public static async ValueTask<ActorVisibleApplicationRelationships> ReadAsync(
        DeclaredApplication source, Uuid tenantId, Uuid userId,
        RestrictedApplicationVisibility visibility, CancellationToken ct)
    {
        var readableTargets = new Dictionary<Uuid, bool>();
        var activeItems = new List<ApplicationRelationshipView>();
        long revision = 0;
        foreach (var relationship in source.ReadApplicationRelationshipHistory())
        {
            var targetId = relationship.View.TargetApplicationId;
            if (!readableTargets.TryGetValue(targetId, out var canRead))
            {
                canRead = await visibility.CanReadApplicationAsync(tenantId, userId,
                    targetId, ct).ConfigureAwait(false);
                readableTargets.Add(targetId, canRead);
            }
            if (!canRead)
                continue;

            revision += relationship.EventCount;
            if (relationship.IsActive)
                activeItems.Add(relationship.View);
        }

        return new ActorVisibleApplicationRelationships(revision, activeItems,
            Fingerprint(activeItems));
    }

    public static async ValueTask<ActorVisibleApplicationRelationshipPreview> ReadPreviewAsync(
        DeclaredApplication source, Uuid tenantId, Uuid userId,
        RestrictedApplicationVisibility visibility, CancellationToken ct)
    {
        var activeItems = new List<ApplicationRelationshipView>(MaximumPreviewItems + 1);
        foreach (var relationship in source.EnumerateApplicationRelationshipHistory())
        {
            if (!relationship.IsActive || !await visibility.CanReadApplicationAsync(tenantId,
                    userId, relationship.View.TargetApplicationId, ct).ConfigureAwait(false))
                continue;

            activeItems.Add(relationship.View);
            if (activeItems.Count > MaximumPreviewItems)
                break;
        }

        return new ActorVisibleApplicationRelationshipPreview(
            activeItems.Take(MaximumPreviewItems).ToArray(),
            activeItems.Count > MaximumPreviewItems);
    }

    static string Fingerprint(IReadOnlyList<ApplicationRelationshipView> items)
    {
        var rows = items.Select(static item => new[]
        {
            item.RelationshipId.ToString(),
            item.TargetApplicationId.ToString(),
            item.RelationshipType,
            item.ActorMemberId.ToString(),
            item.ActorDisplay,
            item.ChangedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        });
        var payload = JsonSerializer.Serialize(rows, CompatibilityJsonContext.Get<IEnumerable<string[]>>());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }
}

static class ApplicationRelationshipConcurrency
{
    const string SourceChangedMessage =
        "The application relationship source changed during this request; retry.";

    public static RequestError SourceChanged() => new(RequestErrorKind.Conflict,
        SourceChangedMessage, isTransient: true);

    public static bool IsSourceChanged(RequestError? error) =>
        error is { Kind: RequestErrorKind.Conflict, IsTransient: true } &&
        error.Message == SourceChangedMessage;

    public static RequestError VisibleRevisionMismatch(long expected, long actual) =>
        new(RequestErrorKind.Conflict,
            $"Expected relationship revision {expected} did not match current " +
            $"actor-visible revision {actual}; refresh and retry.", isTransient: true);
}
