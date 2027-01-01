using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.UserIdentities;

/// <summary>Maps the frozen identity recovery acknowledgment to its HTTP status.</summary>
static class IdentityRecoveryHttp
{
    /// <summary>
    ///     An accepted recovery answers 202 with the fixed acknowledgment, on the first request and on every exact
    ///     retry; every failure keeps Portia's default mapping.
    /// </summary>
    public static IResult? Result(Result<OperationAcceptedResponse> result) =>
        result.IsSuccess
            ? Results.Json(result.Value, ComplianceJsonContext.Default.OperationAcceptedResponse,
                statusCode: StatusCodes.Status202Accepted)
            : null;
}
