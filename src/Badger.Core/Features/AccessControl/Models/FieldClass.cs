using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>A class of restricted fields that is read only with its own tenant permission.</summary>
public sealed record FieldClass(string Name)
{
    public string ReadPermission => $"field.{Name}.read";
}
