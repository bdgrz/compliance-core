using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SourceFacts.Readers;
namespace Badger.Features.SourceFacts.Services;

/// <summary>Creates one immutable request-relative broker receipt selection shared by all closing source families.</summary>
public sealed class RecordedSourceReceiptCutFactory(IDomainEventReader events, INativeEventReceiptReader receipts)
{
    public RecordedSourceReceiptCut Create(Uuid tenant, DateTimeOffset through) => new(tenant, through, events, receipts);
}
