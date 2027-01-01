using Microsoft.AspNetCore.Builder;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
namespace Badger.Hosting.NativeResponses;

public static class NativeFirstResponseEndpointExtensions
{
    public static IEndpointConventionBuilder WithNativeFirstResponse<TRequest>(this IEndpointConventionBuilder builder) =>
        builder.WithMetadata(new NativeFirstResponseEndpoint(typeof(TRequest)));
}
