using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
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
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Services;

/// <summary>Derives email proof and invitation tokens without persisting plaintext.</summary>
public sealed class EmailChallengeTokenKeys
{
    const string Section = "Compliance:EmailDelivery";
    static readonly byte[] DevelopmentKey = SHA256.HashData(
        Encoding.UTF8.GetBytes("bdgrz-development-email-challenge-key-v1"));
    readonly Dictionary<string, byte[]> _keys;

    EmailChallengeTokenKeys(string activeKeyId, Dictionary<string, byte[]> keys)
    {
        ActiveKeyId = activeKeyId;
        _keys = keys;
    }

    public string ActiveKeyId { get; }

    public static EmailChallengeTokenKeys FromConfiguration(IConfiguration configuration,
        bool allowDevelopmentKey)
    {
        var active = configuration[$"{Section}:ActiveTokenKeyId"];
        var keys = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var entry in configuration.GetSection($"{Section}:TokenKeys").GetChildren())
        {
            if (entry.Value is null)
                continue;
            byte[] decoded;
            try
            {
                decoded = Convert.FromBase64String(entry.Value);
            }
            catch (FormatException)
            {
                throw new InvalidOperationException("An email delivery token key is invalid.");
            }
            if (decoded.Length < 32)
                throw new InvalidOperationException("Email delivery token keys must contain at least 32 bytes.");
            keys.Add(entry.Key, decoded);
        }

        if (keys.Count == 0 && allowDevelopmentKey && active is null)
        {
            keys.Add("development", DevelopmentKey);
            active = "development";
        }
        if (string.IsNullOrWhiteSpace(active) || !keys.ContainsKey(active))
            throw new InvalidOperationException("The active email delivery token key is unavailable.");
        return new EmailChallengeTokenKeys(active, keys);
    }

    public string Derive(string keyId, Uuid challengeId, Uuid userId,
        string emailAddress, DateTimeOffset expiresAt) =>
        TryDerive(keyId, challengeId, userId, emailAddress, expiresAt, out var token)
            ? token!
            : throw new InvalidOperationException("The email delivery token key is unavailable.");

    public string DeriveRecovery(string keyId, Uuid challengeId, Uuid userId,
        string emailAddress, DateTimeOffset expiresAt) =>
        TryDeriveRecovery(keyId, challengeId, userId, emailAddress, expiresAt, out var token)
            ? token!
            : throw new InvalidOperationException("The email delivery token key is unavailable.");

    public bool TryDerive(string? keyId, Uuid challengeId, Uuid userId,
        string emailAddress, DateTimeOffset expiresAt, out string? token)
        => TryDerive(keyId, "bdgrz-email-challenge-v1", challengeId, userId,
            emailAddress, expiresAt, out token);

    public bool TryDeriveRecovery(string? keyId, Uuid challengeId, Uuid userId,
        string emailAddress, DateTimeOffset expiresAt, out string? token)
        => TryDerive(keyId, "bdgrz-identity-recovery-v1", challengeId, userId,
            emailAddress, expiresAt, out token);

    bool TryDerive(string? keyId, string purpose, Uuid challengeId, Uuid userId,
        string emailAddress, DateTimeOffset expiresAt, out string? token)
    {
        token = null;
        if (keyId is null || !_keys.TryGetValue(keyId, out var key))
            return false;

        // The random challenge ID provides unique input. The HMAC key is shared by API and
        // worker; retaining the previous key for 15 minutes permits in-flight delivery.
        var input = Encoding.UTF8.GetBytes(string.Join('\n',
            purpose, challengeId.ToString(), userId.ToString(),
            emailAddress, expiresAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)));
        token = Convert.ToHexString(HMACSHA256.HashData(key, input));
        return true;
    }

    public string DeriveInvitation(string keyId, Uuid attemptId, Uuid tenantId,
        string emailAddress, DateTimeOffset expiresAt) =>
        TryDeriveInvitation(keyId, attemptId, tenantId, emailAddress, expiresAt, out var token)
            ? token!
            : throw new InvalidOperationException("The email delivery token key is unavailable.");

    public bool TryDeriveInvitation(string? keyId, Uuid attemptId, Uuid tenantId,
        string emailAddress, DateTimeOffset expiresAt, out string? token)
    {
        token = null;
        if (keyId is null || !_keys.TryGetValue(keyId, out var key))
            return false;

        // Keep the invitation derivation separate from verification challenges. Retain
        // the selected key until every invitation issued under it has expired.
        var input = Encoding.UTF8.GetBytes(string.Join('\n',
            "bdgrz-tenant-invitation-v1", attemptId.ToString(), tenantId.ToString(),
            emailAddress, expiresAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)));
        token = Convert.ToHexString(HMACSHA256.HashData(key, input));
        return true;
    }
}
