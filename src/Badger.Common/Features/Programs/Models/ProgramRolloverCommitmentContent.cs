using Cntryl.Portia;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Programs.Models;

/// <summary>An open commitment preserved with its accountable owner and source engagement.</summary>
public sealed record ProgramRolloverCommitmentContent(
    Uuid CommitmentId,
    string Description,
    Uuid OwnerMemberId,
    DateOnly DueOn,
    Uuid SourceEngagementId,
    Uuid SourceRecordId,
    int SourceRecordVersion,
    string SourceContentSha256);
