using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.NamedRecords;

/// <summary>Maps the frozen acknowledgment of a named record change to its HTTP status.</summary>
static class NamedRecordHttp
{
    /// <summary>
    ///     An accepted change answers 202 with the frozen <see cref="OperationAcceptedResponse" /> on every exact retry;
    ///     every failure keeps Portia's default mapping. The status resource the body names is not mapped yet.
    /// </summary>
    public static IResult? Result(Result<OperationAcceptedResponse> result) =>
        result.IsSuccess
            ? Results.Json(result.Value, ComplianceJsonContext.Default.OperationAcceptedResponse,
                statusCode: StatusCodes.Status202Accepted)
            : null;
}
