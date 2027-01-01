using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>The canonical authored content of one admitted comment: normalized body and compartment with the original actor.</summary>
public sealed record AuditorCommentContent(Uuid ProgramId, Uuid RequestId, Uuid CommentId, string Body,
    string Compartment, Uuid ActorMemberId, string ActorDisplay, DateTimeOffset At);
