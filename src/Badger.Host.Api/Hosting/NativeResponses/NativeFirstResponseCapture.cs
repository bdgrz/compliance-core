using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Hosting.NativeResponses;

/// <summary>One request-local original response; ambiguity fails closed instead of choosing a later result.</summary>
public sealed record NativeFirstResponseCapture(AcceptedOperationBinding Binding, NativeFactReference Fact,
    ImmutableContentRef FirstResponse, FirstResponseDescriptor Response, bool Ambiguous = false);
