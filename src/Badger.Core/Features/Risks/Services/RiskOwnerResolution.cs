using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.Risks.Services;

/// <summary>Resolves risk scope and the platform member a workforce person is correlated with.</summary>
static class RiskOwnerResolution
{
    public static async ValueTask<(bool Exists, Uuid? MemberId)> ResolveAsync(
        IAggregateReader reader, Uuid tenantId, Uuid personId, CancellationToken ct)
    {
        var person = await reader.HydrateAsync(new Person(tenantId, personId), ct)
            .ConfigureAwait(false);
        return (person.IsCreated, person.CorrelatedUserId is { } userId
            ? RbacIds.Member(tenantId, userId)
            : null);
    }

    public static async ValueTask<Result> RequireRiskAsync(IAggregateReader reader,
        Uuid tenantId, Uuid programId, Uuid riskId, CancellationToken ct)
    {
        var risk = await reader.HydrateAsync(new RiskDraft(tenantId, riskId), ct)
            .ConfigureAwait(false);
        return risk.IsCreated && risk.ProgramId == programId
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.NotFound, "The risk was not found."));
    }
}
