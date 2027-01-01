using System.Net;
using System.Net.Mail;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Services;

sealed class SmtpWorkDigestDelivery(EmailChallengeDeliverySettings settings)
    : IWorkDigestDelivery
{
    public async ValueTask<WorkDigestTransportOutcome> SendAsync(Cntryl.Portia.Uuid tenantId,
        WorkDigestDeliveryMessage digest, CancellationToken ct)
    {
        _ = tenantId;
        try
        {
            using var message = new MailMessage(settings.FromAddress!, digest.Recipient)
            {
                Subject = digest.Subject,
                Body = digest.TextBody,
                IsBodyHtml = false,
            };
            var domain = new MailAddress(settings.FromAddress!).Host;
            message.Headers.Add("Message-ID",
                $"<bdgrz-work-digest-{digest.MessageId.ToString().Replace("-", "", StringComparison.Ordinal)}@{domain}>");
            using var client = new SmtpClient(settings.SmtpHost!, settings.SmtpPort)
            {
                EnableSsl = true,
                UseDefaultCredentials = false,
                Credentials = settings.Username is null ? null :
                    new NetworkCredential(settings.Username, settings.Password),
            };
            await client.SendMailAsync(message, ct).ConfigureAwait(false);
            return new WorkDigestTransportOutcome(WorkDigestTransportOutcomeKind.Accepted);
        }
        catch (Exception exception)
        {
            // Only an explicit SMTP 4xx or 5xx reply proves non-acceptance. Every other
            // transport failure may have happened after the relay accepted DATA.
            return Classify(exception);
        }
    }

    internal static WorkDigestTransportOutcome Classify(Exception exception)
    {
        if (exception is not SmtpException smtp)
            return new WorkDigestTransportOutcome(WorkDigestTransportOutcomeKind.Unknown,
                "transport_ambiguous");
        var statusCode = (int)smtp.StatusCode;
        if (statusCode is >= 400 and < 500)
            return new WorkDigestTransportOutcome(
                WorkDigestTransportOutcomeKind.DefiniteTransientRejection,
                "smtp_transient_rejection");
        if (statusCode is >= 500 and < 600)
            return new WorkDigestTransportOutcome(
                WorkDigestTransportOutcomeKind.DefinitePermanentRejection,
                "smtp_permanent_rejection");
        return new WorkDigestTransportOutcome(WorkDigestTransportOutcomeKind.Unknown,
            "transport_ambiguous");
    }
}
