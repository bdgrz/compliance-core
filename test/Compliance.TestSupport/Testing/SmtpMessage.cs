using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Bdgrz.Compliance.Tests.Testing;

sealed record SmtpMessage(string Sender, string Recipient, string Data)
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
