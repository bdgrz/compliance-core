using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
namespace Badger.Features.Remediation.Models;

/// <summary>Guards and result shaping shared by the finding and corrective action command handlers.</summary>
static class FindingCommands
{
    public static async ValueTask<bool> IsActiveMemberAsync(IAggregateReader reader, Uuid tenantId, Uuid memberId,
        CancellationToken ct)
    {
        var member = await reader.HydrateAsync(Member.ForVerification(tenantId, memberId), ct).ConfigureAwait(false);
        return member.IsRegistered && !member.IsSuspended && member.Affiliation != "firm_staff";
    }

    public static RequestError InactiveOwner() => new(RequestErrorKind.Validation,
        "The owner must be an active client member.");

    /// <summary>The first response of a prepared command, or a retryable conflict when the owner changed while it was prepared.</summary>
    public static Result<FirstResponseDescriptor> Prepared(Result guard, FirstResponseDescriptor? response) =>
        !guard.IsSuccess
            ? Result<FirstResponseDescriptor>.Failure(guard.Error!)
            : response is null
                ? Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The record changed while the command was prepared; reload and retry.", true))
                : Result<FirstResponseDescriptor>.Success(response);

    public static string Digest<T>(T request) where T : notnull => AuthoredIntentDigest.Compute(request);
}
