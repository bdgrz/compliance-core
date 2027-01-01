using Badger.Features.Exports.Commands;
namespace Badger.Features.Programs.Models;

public sealed record ProductClientServiceRetirement(string Rationale)
{
    public const string Schema = "product-client-service-retirement.v1";
}
