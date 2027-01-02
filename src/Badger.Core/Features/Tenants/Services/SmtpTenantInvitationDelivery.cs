using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Security.Authentication;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.Tenants.Services;

/// <summary>Sends application-managed invitations with a stable message identity per attempt.</summary>
public sealed class SmtpTenantInvitationDelivery(EmailChallengeDeliverySettings settings)
    : ITenantInvitationDelivery
{
    public async ValueTask SendAsync(Uuid attemptId, Uuid tenantId, string emailAddress,
        string token, CancellationToken ct)
    {
        try
        {
            using var message = new MailMessage(settings.FromAddress!, emailAddress)
            {
                Subject = "Your Badgers organization invitation",
                Body = $"Sign in and verify this email address to accept the invitation for organization {tenantId}. " +
                       $"Your invitation code is {token}. It expires in 7 days.\n",
            };
            var domain = new MailAddress(settings.FromAddress!).Host;
            message.Headers.Add("Message-ID",
                $"<bdgrz-invitation-{attemptId.ToString().Replace("-", "", StringComparison.Ordinal)}@{domain}>");
            using var client = new SmtpClient(settings.SmtpHost!, settings.SmtpPort)
            {
                EnableSsl = true,
                UseDefaultCredentials = false,
                Credentials = settings.Username is null ? null :
                    new NetworkCredential(settings.Username, settings.Password),
            };
            await client.SendMailAsync(message, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // SMTP failures may include recipient addresses or provider secrets; only a redacted category leaves here.
            throw Classify(exception);
        }
    }

    /// <summary>
    ///     A failure is a rejection only when it proves the relay never accepted the message: an unusable message, an
    ///     explicit SMTP reply, or a connection or TLS session that was never established. Anything else may have
    ///     happened after the relay accepted DATA, and the code it carries would then still work.
    /// </summary>
    internal static TenantInvitationDeliveryException Classify(Exception exception)
    {
        if (exception is FormatException or ArgumentException)
            return new TenantInvitationDeliveryException(TenantInvitationDeliveryAttempt.Rejected, "message_invalid");
        if (exception is SmtpException smtp && (int)smtp.StatusCode is >= 400 and < 600)
            return new TenantInvitationDeliveryException(TenantInvitationDeliveryAttempt.Rejected, "smtp_rejection");
        for (var cause = exception; cause is not null; cause = cause.InnerException)
        {
            if (cause is AuthenticationException or SocketException
                {
                    SocketErrorCode: SocketError.ConnectionRefused or SocketError.HostNotFound or
                        SocketError.HostUnreachable or SocketError.NetworkUnreachable
                })
                return new TenantInvitationDeliveryException(TenantInvitationDeliveryAttempt.Rejected,
                    "relay_unreachable");
        }

        return new TenantInvitationDeliveryException(TenantInvitationDeliveryAttempt.Unknown, "transport_ambiguous");
    }
}
