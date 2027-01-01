using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Risks.Services;

/// <summary>Guards and result shaping shared by the risk governance command handlers.</summary>
static class RiskCommands
{
    public const int MaximumTextLength = 4000;
    public const int MaximumTitleLength = 200;

    /// <summary>The frozen unit response and its mutation result.</summary>
    public static Task<(FirstResponseDescriptor Response, ImmutableContentRef Result)> FreezeUnitAsync(
        IImmutableContentStore content, Uuid tenantId, CancellationToken ct) =>
        FindingContent.FreezeAsync(content, tenantId, UnitResult.Schema, new UnitResult(), ct);

    /// <summary>The closed result of an accepted, replayed or conflicting unit operation.</summary>
    public static async ValueTask<Result> UnitAsync(IImmutableContentStore content, Uuid tenantId,
        Result<AcceptedAppendResult> outcome, CancellationToken ct)
    {
        var response = await FindingContent.ResponseAsync<UnitResult>(content, tenantId, outcome, ct)
            .ConfigureAwait(false);
        return response.IsSuccess ? Result.Success : Result.Failure(response.Error!);
    }

    /// <summary>True when the text is empty, whitespace or longer than the bound.</summary>
    public static bool InvalidText(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Trim().Length > MaximumTextLength;

    /// <summary>The distinct non-empty evidence request ids in authored order.</summary>
    public static List<Uuid> Distinct(IReadOnlyList<Uuid>? ids) =>
        [.. (ids ?? []).Where(static id => id != Uuid.Empty).Distinct()];

    /// <summary>Checks that every named evidence request is an open or fulfilled request of the program.</summary>
    public static async ValueTask<RequestError?> RequireCitableEvidenceAsync(IAggregateReader reader, Uuid tenantId,
        Uuid programId, IEnumerable<Uuid> ids, CancellationToken ct)
    {
        foreach (var id in ids)
        {
            var request = await reader.HydrateAsync(new EvidenceRequest(tenantId, programId, id), ct)
                .ConfigureAwait(false);
            if (request.Status is not (EvidenceRequest.Open or EvidenceRequest.Fulfilled))
                return new RequestError(RequestErrorKind.Validation,
                    "Every evidence request must be an open or fulfilled request in this program.");
        }

        return null;
    }

    /// <summary>The validation failure of the content of an action, or null.</summary>
    public static CommandFailure? ValidateAction(string? title, string? targetState, string? expectedEvidence,
        DateOnly dueOn, Uuid accountableMemberId, DateTimeOffset now)
    {
        if (accountableMemberId == Uuid.Empty || string.IsNullOrWhiteSpace(title) ||
            title.Trim().Length > MaximumTitleLength || InvalidText(targetState) || InvalidText(expectedEvidence))
            return CommandFailure.InvalidContent(
                "A treatment action requires a title of at most 200 characters, a target state, expected evidence, and an accountable member.");
        return dueOn < DateOnly.FromDateTime(now.UtcDateTime)
            ? CommandFailure.InvalidContent("A treatment action cannot be due in the past.")
            : null;
    }
}
