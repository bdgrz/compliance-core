using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Workforce.Models;

/// <summary>Exact producing native transition and prior values; historical bodies are never selected from live current state.</summary>
public sealed record PersonChangeContent(PersonHeader? Before, ImmutableContentRef? BeforeContent,
    PersonHeader After, ImmutableContentRef Content, string CommandKind, bool Changed, PersonMemberLink? MemberLink = null);
