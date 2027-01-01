using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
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
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evidence.Rules;

/// <summary>The content rules of evidence request commands and the schemas of their frozen responses.</summary>
static class EvidenceRequestRules
{
    public const int MaximumTitleLength = 200;
    public const int MaximumTextLength = 4000;

    /// <summary>Schema of the frozen request view.</summary>
    public const string ViewSchema = "EvidenceRequest.EvidenceRequestView.v1";

    /// <summary>The normalized opening terms, or the reason the content is invalid.</summary>
    public static CommandFailure? ValidateOpen(string? title, string? instructions, Uuid ownerMemberId, Uuid? controlId,
        DateOnly dueOn, DateTimeOffset openedAt)
    {
        var cleanTitle = title?.Trim() ?? "";
        var cleanInstructions = instructions?.Trim() ?? "";
        if (cleanTitle.Length is 0 or > MaximumTitleLength)
            return CommandFailure.InvalidContent("An evidence request requires a title of at most 200 characters.");
        if (cleanInstructions.Length is 0 or > MaximumTextLength)
            return CommandFailure.InvalidContent("An evidence request requires instructions of at most 4000 characters.");
        if (ownerMemberId == Uuid.Empty || controlId == Uuid.Empty)
            return CommandFailure.InvalidContent("An evidence request requires an owner.");
        return dueOn < DateOnly.FromDateTime(openedAt.UtcDateTime)
            ? CommandFailure.InvalidContent("An evidence request cannot be due in the past.")
            : null;
    }

    /// <summary>The failure of a cancellation rationale, or null.</summary>
    public static CommandFailure? ValidateCancel(string? rationale) =>
        string.IsNullOrWhiteSpace(rationale) || rationale.Trim().Length > MaximumTextLength
            ? CommandFailure.InvalidContent("Cancelling an evidence request requires a rationale.")
            : null;
}
