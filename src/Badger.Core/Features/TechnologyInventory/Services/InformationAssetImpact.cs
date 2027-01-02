using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Services;

/// <summary>Recomputes a flow's carried classification under a proposed asset change (M0-D08).</summary>
public static class InformationAssetImpact
{
    public static DataFlowImpactView Evaluate(DataFlowView flow, Uuid changedAssetId,
        string proposedClassification, string proposedLifecycle,
        IReadOnlyDictionary<Uuid, InformationAssetContent> carried, bool encryptionWaived)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(carried);
        var classifications = new List<string>();
        var anyActive = false;
        foreach (var assetId in flow.Content.InformationAssetIds)
        {
            var (classification, lifecycle) = assetId == changedAssetId
                ? (proposedClassification, proposedLifecycle)
                : carried.TryGetValue(assetId, out var content)
                    ? (content.Classification, content.Lifecycle)
                    // An unknown asset is ranked by the flow's recorded value so it never lowers it.
                    : (flow.Content.Classification, TechnologyInventoryRules.Active);
            classifications.Add(classification);
            anyActive |= lifecycle == TechnologyInventoryRules.Active;
        }
        var recomputed = classifications.MaxBy(TechnologyInventoryRules.Rank) ??
                         flow.Content.Classification;
        var violation = TechnologyInventoryRules.RequiresEncryption(recomputed) &&
                        !(flow.Content.EncryptedInTransit && flow.Content.EncryptedAtRest) &&
                        !encryptionWaived;
        return new DataFlowImpactView(flow.DataFlowId, flow.Revision, flow.Content.Classification,
            recomputed, recomputed != flow.Content.Classification,
            flow.Content.EncryptedInTransit, flow.Content.EncryptedAtRest,
            flow.Content.ExceptionReference, violation, !anyActive);
    }
}
