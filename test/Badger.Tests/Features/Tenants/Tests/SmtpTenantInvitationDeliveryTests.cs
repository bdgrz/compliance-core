using System.Net;
using System.Net.Mail;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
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
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Tenants.Tests;

[Collection(SmtpInvitationCollectionDefinition.Name)]
public sealed class SmtpTenantInvitationDeliveryTests
{
    [Fact]
    public async Task ShouldDeliverInvitationWithStableMessageIdentityGivenSameAttemptRetried()
    {
        // Arrange
        await using var inbox = new LoopbackSmtpInbox(connectionCount: 2);
        var settings = new EmailChallengeDeliverySettings("smtp", "127.0.0.1", inbox.Port,
            "sender@example.com", null, null);
        var delivery = new SmtpTenantInvitationDelivery(settings);
        var attemptId = Uuid.CreateVersion4();
        var tenantId = Uuid.CreateVersion4();
        const string recipient = "collaborator@example.com";
        const string token = "controlled-invitation-code";
        var validationCount = 0;

        // SmtpClient exposes its TLS callback through this obsolete API. This collection
        // runs without parallel tests; pin only this ephemeral certificate and restore it.
#pragma warning disable SYSLIB0014
        var previousValidation = ServicePointManager.ServerCertificateValidationCallback;
        ServicePointManager.ServerCertificateValidationCallback = (_, certificate, _, errors) =>
        {
            Interlocked.Increment(ref validationCount);
            return certificate is not null
                   && errors is SslPolicyErrors.None or SslPolicyErrors.RemoteCertificateChainErrors
                   && certificate.GetRawCertData().AsSpan().SequenceEqual(inbox.Certificate.RawData);
        };
#pragma warning restore SYSLIB0014
        try
        {
            // Act
            await delivery.SendAsync(attemptId, tenantId, recipient, token, inbox.CancellationToken);
            await delivery.SendAsync(attemptId, tenantId, recipient, token, inbox.CancellationToken);
            await inbox.Completion;

            // Assert
            Assert.Equal(2, validationCount);
            Assert.Equal(2, inbox.StartTlsRequests);
            Assert.Equal(2, inbox.CompletedMessages.Count);
            var expectedMessageId =
                $"<bdgrz-invitation-{attemptId.ToString().Replace("-", "", StringComparison.Ordinal)}@example.com>";
            foreach (var message in inbox.CompletedMessages)
            {
                Assert.Equal("MAIL FROM:<sender@example.com>", message.Sender);
                Assert.Equal($"RCPT TO:<{recipient}>", message.Recipient);
                Assert.Equal(expectedMessageId, message.Header("Message-ID"));
                Assert.Equal("Your Badgers organization invitation", message.Header("Subject"));
                Assert.Contains($"organization {tenantId}", message.Body, StringComparison.Ordinal);
                Assert.Contains($"Your invitation code is {token}.", message.Body, StringComparison.Ordinal);
            }
        }
        finally
        {
#pragma warning disable SYSLIB0014
            ServicePointManager.ServerCertificateValidationCallback = previousValidation;
#pragma warning restore SYSLIB0014
        }
    }

    [Fact]
    public async Task ShouldRejectUnpinnedCertificateWithoutDeliveringGivenDifferentServerCertificate()
    {
        // Arrange
        await using var inbox = new LoopbackSmtpInbox(connectionCount: 1, expectTlsRejection: true);
        using var pinnedCertificate = LoopbackSmtpInbox.CreateCertificate();
        var settings = new EmailChallengeDeliverySettings("smtp", "127.0.0.1", inbox.Port,
            "sender@example.com", null, null);
        var delivery = new SmtpTenantInvitationDelivery(settings);
        const string recipient = "private-recipient@example.com";
        const string token = "private-invitation-code";
        var rejectedCertificate = false;

#pragma warning disable SYSLIB0014
        var previousValidation = ServicePointManager.ServerCertificateValidationCallback;
        ServicePointManager.ServerCertificateValidationCallback = (_, certificate, _, errors) =>
        {
            var accepted = certificate is not null
                           && errors is SslPolicyErrors.None or SslPolicyErrors.RemoteCertificateChainErrors
                           && certificate.GetRawCertData().AsSpan().SequenceEqual(pinnedCertificate.RawData);
            rejectedCertificate = !accepted;
            return accepted;
        };
#pragma warning restore SYSLIB0014
        try
        {
            // Act
            var failure = await Assert.ThrowsAsync<TenantInvitationDeliveryException>(async () =>
                await delivery.SendAsync(Uuid.CreateVersion4(), Uuid.CreateVersion4(),
                    recipient, token, inbox.CancellationToken));
            await inbox.Completion;

            // Assert
            Assert.True(rejectedCertificate);
            Assert.Equal(1, inbox.StartTlsRequests);
            Assert.Empty(inbox.CompletedMessages);
            Assert.Equal(TenantInvitationDeliveryAttempt.Rejected, failure.Result);
            Assert.Equal("Invitation delivery failed.", failure.Message);
            Assert.DoesNotContain(recipient, failure.ToString(), StringComparison.Ordinal);
            Assert.DoesNotContain(token, failure.ToString(), StringComparison.Ordinal);
        }
        finally
        {
#pragma warning disable SYSLIB0014
            ServicePointManager.ServerCertificateValidationCallback = previousValidation;
#pragma warning restore SYSLIB0014
        }
    }

    [Fact]
    public async Task ShouldHideRecipientAndTokenGivenMalformedRecipient()
    {
        // Arrange
        var settings = new EmailChallengeDeliverySettings("smtp", "smtp.example.com", 587,
            "sender@example.com", null, null);
        var delivery = new SmtpTenantInvitationDelivery(settings);
        const string recipient = "not-an-address";
        const string token = "private-invitation-token";

        // Act
        var failure = await Assert.ThrowsAsync<TenantInvitationDeliveryException>(async () =>
            await delivery.SendAsync(Uuid.CreateVersion4(), Uuid.CreateVersion4(),
                recipient, token, CancellationToken.None));

        // Assert
        Assert.Equal(TenantInvitationDeliveryAttempt.Rejected, failure.Result);
        Assert.Equal("Invitation delivery failed.", failure.Message);
        Assert.DoesNotContain(recipient, failure.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(token, failure.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("permanent_reply", TenantInvitationDeliveryAttempt.Rejected)]
    [InlineData("transient_reply", TenantInvitationDeliveryAttempt.Rejected)]
    [InlineData("connection_refused", TenantInvitationDeliveryAttempt.Rejected)]
    [InlineData("connection_reset", TenantInvitationDeliveryAttempt.Unknown)]
    [InlineData("timeout", TenantInvitationDeliveryAttempt.Unknown)]
    [InlineData("unexplained", TenantInvitationDeliveryAttempt.Unknown)]
    public void ShouldCallDeliveryRejectedOnlyGivenProofTheRelayNeverAcceptedIt(string failure, string expected)
    {
        // Arrange
        Exception exception = failure switch
        {
            "permanent_reply" => new SmtpException(SmtpStatusCode.MailboxUnavailable, "private reply"),
            "transient_reply" => new SmtpException(SmtpStatusCode.ServiceNotAvailable, "private reply"),
            "connection_refused" => new SmtpException("private reply",
                new SocketException((int)SocketError.ConnectionRefused)),
            "connection_reset" => new SmtpException("private reply",
                new IOException("private reply", new SocketException((int)SocketError.ConnectionReset))),
            "timeout" => new SmtpException(SmtpStatusCode.GeneralFailure, "private reply"),
            _ => new InvalidOperationException("private reply"),
        };

        // Act
        var classified = SmtpTenantInvitationDelivery.Classify(exception);

        // Assert
        Assert.Equal(expected, classified.Result);
        Assert.DoesNotContain("private reply", classified.ToString(), StringComparison.Ordinal);
    }

    internal sealed record SmtpMessage(string Sender, string Recipient, string Data)
    {
        public string Header(string name) => Data.Split("\r\n", StringSplitOptions.None)
            .TakeWhile(line => line.Length != 0)
            .Single(line => line.StartsWith($"{name}:", StringComparison.OrdinalIgnoreCase))
            [(name.Length + 1)..].Trim();

        public string Body
        {
            get
            {
                var body = Data[(Data.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4)..];
                return Header("Content-Transfer-Encoding") switch
                {
                    "base64" => Encoding.ASCII.GetString(Convert.FromBase64String(body)),
                    // The invitation's ASCII body needs only soft-line-break normalization.
                    "quoted-printable" => body.Replace("=\r\n", "", StringComparison.Ordinal),
                    _ => body,
                };
            }
        }
    }

    internal sealed class LoopbackSmtpInbox : IAsyncDisposable
    {
        readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        readonly CancellationTokenSource _lifetime;
        readonly bool _expectTlsRejection;

        public LoopbackSmtpInbox(int connectionCount, bool expectTlsRejection = false,
            TimeSpan? lifetime = null)
        {
            var timeout = lifetime ?? TimeSpan.FromSeconds(15);
            if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromMinutes(3))
                throw new ArgumentOutOfRangeException(nameof(lifetime));
            _lifetime = new CancellationTokenSource(timeout);
            _expectTlsRejection = expectTlsRejection;
            Certificate = CreateCertificate();
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            Completion = ReceiveAsync(connectionCount);
        }

        public X509Certificate2 Certificate { get; }
        public int Port { get; }
        public int StartTlsRequests { get; private set; }
        public List<SmtpMessage> CompletedMessages { get; } = [];
        public Task Completion { get; }
        public CancellationToken CancellationToken => _lifetime.Token;

        public static X509Certificate2 CreateCertificate()
        {
            using var key = RSA.Create(2048);
            var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1);
            var names = new SubjectAlternativeNameBuilder();
            names.AddIpAddress(IPAddress.Loopback);
            request.CertificateExtensions.Add(names.Build());
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
            return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(10));
        }

        async Task ReceiveAsync(int connectionCount)
        {
            for (var index = 0; index < connectionCount; index++)
            {
                using var client = await _listener.AcceptTcpClientAsync(CancellationToken);
                var network = client.GetStream();
                using var plaintextReader = new StreamReader(network, Encoding.ASCII, false, 1024, leaveOpen: true);
                await using var plaintextWriter = Writer(network);
                await ReplyAsync(plaintextWriter, "220 localhost controlled SMTP inbox");
                Assert.StartsWith("EHLO ", await ReadAsync(plaintextReader), StringComparison.Ordinal);
                await ReplyAsync(plaintextWriter, "250-localhost");
                await ReplyAsync(plaintextWriter, "250 STARTTLS");
                Assert.Equal("STARTTLS", await ReadAsync(plaintextReader));
                StartTlsRequests++;
                await ReplyAsync(plaintextWriter, "220 Ready to start TLS");

                try
                {
                    await using var tls = new SslStream(network, leaveInnerStreamOpen: true);
                    await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                    {
                        ServerCertificate = Certificate,
                        EnabledSslProtocols = SslProtocols.None,
                        ClientCertificateRequired = false,
                        CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
                    }, CancellationToken);
                    using var reader = new StreamReader(tls, Encoding.ASCII, false, 1024, leaveOpen: true);
                    await using var writer = Writer(tls);
                    Assert.StartsWith("EHLO ", await ReadAsync(reader), StringComparison.Ordinal);
                    await ReplyAsync(writer, "250 localhost");
                    var sender = await ReadAsync(reader);
                    Assert.StartsWith("MAIL FROM:", sender, StringComparison.Ordinal);
                    await ReplyAsync(writer, "250 Sender accepted");
                    var recipient = await ReadAsync(reader);
                    Assert.StartsWith("RCPT TO:", recipient, StringComparison.Ordinal);
                    await ReplyAsync(writer, "250 Recipient accepted");
                    Assert.Equal("DATA", await ReadAsync(reader));
                    await ReplyAsync(writer, "354 End data with <CRLF>.<CRLF>");
                    var data = new StringBuilder();
                    while (await ReadAsync(reader) is { } line && line != ".")
                        data.Append(line.StartsWith("..", StringComparison.Ordinal) ? line[1..] : line).Append("\r\n");
                    CompletedMessages.Add(new SmtpMessage(sender, recipient, data.ToString()));
                    await ReplyAsync(writer, "250 Message accepted");
                    Assert.Equal("QUIT", await ReadAsync(reader));
                    await ReplyAsync(writer, "221 Goodbye");
                }
                catch (Exception failure) when (_expectTlsRejection
                                                && failure is AuthenticationException or IOException)
                {
                    // A client rejecting our unpinned certificate closes the TLS connection.
                }
            }
        }

        static StreamWriter Writer(Stream stream) => new(stream, Encoding.ASCII, 1024, leaveOpen: true)
        {
            NewLine = "\r\n",
            AutoFlush = true,
        };

        async Task<string> ReadAsync(StreamReader reader) =>
            await reader.ReadLineAsync(CancellationToken) ?? throw new EndOfStreamException("SMTP peer disconnected.");

        Task ReplyAsync(StreamWriter writer, string line) => writer.WriteLineAsync(line.AsMemory(), CancellationToken);

        public async ValueTask DisposeAsync()
        {
            await _lifetime.CancelAsync();
            _listener.Stop();
            try
            {
                await Completion;
            }
            catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
            {
                // Cancel pending accept/read operations if an assertion interrupted the exchange.
            }
            finally
            {
                Certificate.Dispose();
                _lifetime.Dispose();
            }
        }
    }
}
