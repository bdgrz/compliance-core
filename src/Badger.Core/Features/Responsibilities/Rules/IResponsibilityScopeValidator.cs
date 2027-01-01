using Cntryl.Portia;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Responsibilities.Rules;

/// <summary>Validates responsibility scopes through the feature that owns the source record.</summary>
public interface IResponsibilityScopeValidator
{
    ValueTask<Result> ValidateAsync(Uuid tenantId, ResponsibilityScope scope,
        CancellationToken ct = default);
}
