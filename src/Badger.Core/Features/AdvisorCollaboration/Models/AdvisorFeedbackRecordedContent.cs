using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AdvisorCollaboration.Models;

/// <summary>The exact original contribution composed from its actual native fact and admitted immutable bytes.</summary>
public sealed record AdvisorFeedbackRecordedContent(AdvisorFeedbackRecorded Fact, string Body)
{
    public Uuid TenantId => Fact.TenantId;
    public Uuid ProgramId => Fact.ProgramId;
    public Uuid HandoffId => Fact.HandoffId;
    public Uuid FeedbackId => Fact.FeedbackId;
    public Uuid RecordId => Fact.RecordId;
    public Uuid RecordVersionId => Fact.RecordVersionId;
    public string Kind => Fact.Kind;
    public ActorReference Author => Fact.Author;
    public DateTimeOffset CreatedAt => Fact.CreatedAt;
    public AdvisorRecordVersion? SelectedSource => Fact.SelectedSource;
    public OperationProvenance Operation => Fact.Operation;
    public ImmutableContentRef Intent => Fact.Intent;
    public DomainEventMetadata Metadata => Fact.Metadata;
}
