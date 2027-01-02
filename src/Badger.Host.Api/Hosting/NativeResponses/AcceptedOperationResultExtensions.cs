using Badger.Features.NativeOperations.Models;
namespace Badger.Hosting.NativeResponses;

/// <summary>Maps an accepted operation to 202 with its status location.</summary>
/// <remarks>
///     Mappings call this instead of an inline handler because Portia's endpoint generator cannot bind a lambda that
///     uses <see cref="ComplianceJsonContext" /> members emitted by the JSON source generator, and then skips the route.
/// </remarks>
static class AcceptedOperationResultExtensions
{
    public static PortiaEndpointConfiguration<TRequest, OperationAcceptedResponse> OnAcceptedOperation<TRequest>(
        this PortiaEndpointConfiguration<TRequest, OperationAcceptedResponse> config)
        where TRequest : IRequest<OperationAcceptedResponse>
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.Produces<OperationAcceptedResponse>(StatusCodes.Status202Accepted, "application/json")
            .OnNativeResult(Respond);
    }

    static IResult? Respond(HttpContext http, Result<OperationAcceptedResponse> result)
    {
        if (!result.IsSuccess)
            return null;
        http.Response.Headers.Location = result.Value.StatusUrl;
        return Results.Json(result.Value, ComplianceJsonContext.Default.OperationAcceptedResponse,
            statusCode: StatusCodes.Status202Accepted);
    }
}
