using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Policies.Models;
namespace Badger.Features.Policies.Rules;

/// <summary>Compact discovery identity at one native source cut, including a discarded identity tombstone.</summary>
public sealed record PolicyDirectoryRow(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    string Identifier, PolicyAuthorityHeader Header, long NativeSequence);
