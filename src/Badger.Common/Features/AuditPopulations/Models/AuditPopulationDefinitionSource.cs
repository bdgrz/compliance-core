using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditPopulations.Models;

/// <summary>Exact frozen period-close fact used to define a population.</summary>
public sealed record AuditPopulationDefinitionSource(SourceFactLocator CloseFact, string CloseMetadataSha256)
{
    public const string Schema = "audit-population-definition-source.v1";
}
