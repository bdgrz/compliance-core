using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Queries;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Reads the status of the current verification challenge: the address says whether it is verified, issued or
///     expired, and the delivery process's ledger says whether the message was delivered, is pending or failed.
/// </summary>
public sealed class GetEmailChallengeStatusHandler(IAggregateReader reader, IEmailChallengeDeliveryLedger deliveries,
    TimeProvider clock) : IRequestHandler<GetEmailChallengeStatus, EmailChallengeStatusView>
{
    public async ValueTask<Result<EmailChallengeStatusView>> HandleAsync(
        IRequestContext<GetEmailChallengeStatus> context, CancellationToken ct)
    {
        if (!EmailAddresses.TryNormalize(context.Request.EmailAddress, out var normalized))
            return Result<EmailChallengeStatusView>.Failure(new RequestError(RequestErrorKind.Validation,
                "Enter a valid email address."));

        var address = await reader.HydrateAsync(new EmailAddress(normalized), ct).ConfigureAwait(false);
        if (address.Owner != context.Request.UserId)
            return Result<EmailChallengeStatusView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The email address was not found."));
        var delivery = address.CurrentChallengeId is { } challengeId
            ? await deliveries.ReadAsync(challengeId, ct).ConfigureAwait(false)
            : null;
        return Result<EmailChallengeStatusView>.Success(address.GetChallengeStatus(clock.GetUtcNow(),
            delivery?.Status ?? "pending"));
    }
}
