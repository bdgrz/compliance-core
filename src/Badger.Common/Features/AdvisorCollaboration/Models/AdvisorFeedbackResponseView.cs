using Badger.Features.AccessControl.Models;
namespace Badger.Features.AdvisorCollaboration.Models;

/// <summary>An attributed internal response to advisor feedback.</summary>
public sealed record AdvisorFeedbackResponseView(string Response, ActorReference RespondedBy,
    DateTimeOffset RespondedAt);
