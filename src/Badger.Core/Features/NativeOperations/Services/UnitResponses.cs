using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.NativeOperations.Services;

/// <summary>Freezes and maps the first response of an operation whose declared result is Unit.</summary>
public static class UnitResponses
{
    /// <summary>Writes the empty result content and describes it as the HTTP 200 first response.</summary>
    public static async Task<FirstResponseDescriptor> FreezeAsync(IImmutableContentStore content, string realm,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var body = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), UnitResult.Schema, new UnitResult(), ct)
            .ConfigureAwait(false);
        return new FirstResponseDescriptor(200, ImmutableContentStoreExtensions.JsonMediaType, UnitResult.Schema,
            new StandardResponseBody(body));
    }

    /// <summary>
    ///     Maps a closed acceptance to a Unit result. A commit or exact replay succeeds, a changed binding conflicts,
    ///     and any error listed in <paramref name="terminalNoOps" /> is a named terminal outcome that needs no append,
    ///     such as a receiver that arrives after the owner moved past what it answers.
    /// </summary>
    public static Result ToResult(Result<AcceptedAppendResult> accepted, params RequestError[] terminalNoOps)
    {
        if (!accepted.IsSuccess)
            return Array.IndexOf(terminalNoOps, accepted.Error) >= 0 ? Result.Success : Result.Failure(accepted.Error!);
        return accepted.Value switch
        {
            AcceptedAppendResult.Committed or AcceptedAppendResult.Replayed => Result.Success,
            _ => Result.Failure(AcceptedAppendResult.ConflictError),
        };
    }
}
