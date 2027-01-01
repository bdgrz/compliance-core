using Badger.Features.Applications.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Hosting.NativeResponses;

/// <summary>Writes verified frozen bytes without reserializing a current resource or replacing the response feature.</summary>
public sealed class NativeFirstResponseBytes(int status, string contentType, ReadOnlyMemory<byte> bytes) : IResult, IStatusCodeHttpResult
{
    public int? StatusCode => status;
    public async Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.StatusCode = status;
        httpContext.Response.ContentType = contentType;
        httpContext.Response.ContentLength = bytes.Length;
        if (bytes.Length != 0)
            await httpContext.Response.Body.WriteAsync(bytes, httpContext.RequestAborted).ConfigureAwait(false);
    }
}
