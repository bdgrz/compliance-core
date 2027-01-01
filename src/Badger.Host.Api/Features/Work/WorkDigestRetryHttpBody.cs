using System.Text.Json.Serialization;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Operations.Models;
using Badger.Features.SourceFacts.Readers;
namespace Badger.Features.Work;

/// <summary>The authored retry evidence; owner and command identities come from the canonical route.</summary>
sealed record WorkDigestRetryHttpBody(
    [property: JsonRequired] string EvidenceReference,
    [property: JsonRequired] string Rationale,
    [property: JsonRequired] long ExpectedRevision);
