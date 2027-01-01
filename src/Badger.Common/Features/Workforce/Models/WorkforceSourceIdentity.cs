using Badger.Features.Evidence.Models;
namespace Badger.Features.Workforce.Models;

/// <summary>Stable source object and immutable source revision; source IDs are case-sensitive.</summary>
public sealed record WorkforceSourceIdentity(string SourceKind, string SourceSystem,
    string SourceRecordId, string SourceRevision);
