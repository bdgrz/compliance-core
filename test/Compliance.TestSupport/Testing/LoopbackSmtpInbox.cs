using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Bdgrz.Compliance.Tests.Testing;

sealed class LoopbackSmtpInbox : IAsyncDisposable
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
