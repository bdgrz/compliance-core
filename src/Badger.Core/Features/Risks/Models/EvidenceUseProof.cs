using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Risks.Models;

/// <summary>The held fulfilment of one evidence request: the fulfilment fact and the grant that holds it.</summary>
public sealed record EvidenceUseProof(Uuid EvidenceRequestId, NativeFactReference Fulfilment, NativeFactReference Grant);
