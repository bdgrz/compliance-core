using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AccessControl;

/// <summary>Maps the frozen administrator transition response to its HTTP status.</summary>
static class AdministratorTransitionHttp
{
    /// <summary>
    ///     An accepted transition answers 202 with the frozen response body while the process continues; a completed
    ///     one and every failure keep Portia's default mapping.
    /// </summary>
    public static IResult? Result(Result<AdministratorTransitionResponse> result) =>
        result.IsSuccess && result.Value!.State == AdministratorTransitionResponseState.Accepted
            ? Results.Json(result.Value, ComplianceJsonContext.Default.AdministratorTransitionResponse,
                statusCode: StatusCodes.Status202Accepted)
            : null;
}
