using System.Globalization;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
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
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Processes;

/// <summary>
///     The unordered access review launch fan-out. The root is a campaign's <see cref="AccessReviewCampaignLaunched" />
///     fact; its targets are the item ids of the launch's complete intent manifest, one
///     <see cref="MaterializeAccessReviewItem" /> receiver per target in canonical key order. No receiver depends on
///     another, and the deterministic item identity makes a crash, a replay or a resumed run converge on one item.
/// </summary>
static class AccessReviewLaunchFanOut
{
    public const string Materialize = "materialize";

    public static ProcessDefinition Definition() => new(AccessReviewEffects.LaunchFanOutName,
        [nameof(AccessReviewCampaignLaunched)], false,
        [
            new ProcessStageDefinition(Materialize, [nameof(MaterializeAccessReviewItem)],
                "One receiver command per item in the launch manifest; items are independent."),
        ], [], Receiver);

    /// <summary>The command id the process driver derives for the receiver of one item of the launch.</summary>
    public static Uuid ReceiverCommandId(Uuid rootSourceEventId, string target, string episode) =>
        AccessReviewEffects.ReceiverCommandId(AccessReviewEffects.LaunchFanOutName, rootSourceEventId,
            nameof(MaterializeAccessReviewItem), target, episode);

    static async ValueTask<IRequest<ReceiverOutcome>?> Receiver(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        if (step.Target is null)
            return null;
        var record = step.Record;
        var realm = record.Key.Realm;
        var tenant = Uuid.Parse(realm, CultureInfo.InvariantCulture);
        var campaignId = Uuid.Parse(record.Source.Stream.Resource, CultureInfo.InvariantCulture);
        var itemId = Uuid.Parse(step.Target, CultureInfo.InvariantCulture);
        ImmutableContentRef intent;
        try
        {
            var intents = await services.GetRequiredService<AccessReviewManifests>().IntentsAsync(realm, record.Intent, ct)
                .ConfigureAwait(false);
            if (!intents.TryGetValue(itemId, out intent!))
                throw new InvalidOperationException($"{step.Target} is not selected by the process record.");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new SourceFactVerificationException($"The frozen launch cannot be verified yet: {exception.Message}");
        }

        return new MaterializeAccessReviewItem(step.CommandId, record.Source,
            AccessReviewEffects.ItemStream(tenant, campaignId, itemId), record.Key.RootOperationId,
            AccessReviewEffects.Generation, null, intent, campaignId, itemId);
    }
}
