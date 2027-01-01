using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
namespace Badger.Features.Tenants.Services;

/// <summary>Freezes the immediate Unit response of the invitation commands.</summary>
static class TenantInvitationResponses
{
    /// <summary>Writes the Unit result content and describes it as the HTTP 200 first response.</summary>
    public static async Task<FirstResponseDescriptor> FreezeUnitAsync(IImmutableContentStore content, string realm,
        Uuid logicalId, CancellationToken ct)
    {
        var result = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(logicalId, UnitResult.Schema),
            UnitResult.Schema, new UnitResult(), ct).ConfigureAwait(false);
        return new FirstResponseDescriptor(200, ImmutableContentStoreExtensions.JsonMediaType, UnitResult.Schema,
            new StandardResponseBody(result));
    }

    /// <summary>The result of a closed acceptance outcome: committed and replayed succeed, a changed intent conflicts.</summary>
    public static Result Of(Result<AcceptedAppendResult> accepted) =>
        !accepted.IsSuccess
            ? Result.Failure(accepted.Error!)
            : accepted.Value is AcceptedAppendResult.Committed or AcceptedAppendResult.Replayed
                ? Result.Success
                : Result.Failure(AcceptedAppendResult.ConflictError);
}
