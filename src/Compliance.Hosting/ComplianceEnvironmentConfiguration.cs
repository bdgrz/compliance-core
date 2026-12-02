using System.Collections;
using Microsoft.Extensions.Configuration.EnvironmentVariables;

namespace Bdgrz.Compliance.Hosting;

/// <summary>Adds readable environment variable names without changing existing configuration keys.</summary>
public static class ComplianceEnvironmentConfiguration
{
    public static void AddComplianceEnvironmentAliases(this ConfigurationManager configuration,
        IReadOnlyDictionary<string, string?>? environment = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        // Remain at environment-variable precedence: later command-line and test sources still win.
        var index = -1;
        for (var i = 0; i < configuration.Sources.Count; i++)
            if (configuration.Sources[i] is EnvironmentVariablesConfigurationSource)
                index = i;
        configuration.Sources.Insert(index + 1, new AliasSource(environment));
    }

    sealed class AliasSource(IReadOnlyDictionary<string, string?>? environment) : IConfigurationSource
    {
        public IConfigurationProvider Build(IConfigurationBuilder builder) => new AliasProvider(environment);
    }

    sealed class AliasProvider(IReadOnlyDictionary<string, string?>? supplied) : ConfigurationProvider
    {
        static readonly (string Variable, string Key)[] Aliases =
        [
            ("FITZ_ENDPOINT", "Fitz:Endpoint"),
            ("FITZ_APPLICATION_NAME", "Fitz:ApplicationName"),
            ("FITZ_STARTUP_TIMEOUT_SECONDS", "Fitz:StartupTimeoutSeconds"),
            ("CASSIE_CONNECTION_STRING", "Cassie:ConnectionString"),
            ("COMPLIANCE_AUTHENTICATION_MODE", "Compliance:Authentication:Mode"),
            ("COMPLIANCE_AUTHENTICATION_AUTHORITY", "Compliance:Authentication:Authority"),
            ("COMPLIANCE_AUTHENTICATION_AUDIENCE", "Compliance:Authentication:Audience"),
            ("COMPLIANCE_AUTHENTICATION_CLIENT_ID", "Compliance:Authentication:ClientId"),
            ("COMPLIANCE_AUTHENTICATION_SCOPES", "Compliance:Authentication:Scopes"),
            ("COMPLIANCE_AUTHENTICATION_AUTHORIZATION_AUDIENCE", "Compliance:Authentication:AuthorizationAudience"),
            ("COMPLIANCE_AUTHENTICATION_REQUIRE_HTTPS_METADATA", "Compliance:Authentication:RequireHttpsMetadata"),
            ("COMPLIANCE_AUTHENTICATION_RESOURCES_BADGERS_AUTHORITY", "Compliance:Authentication:Resources:Badgers:Authority"),
            ("COMPLIANCE_AUTHENTICATION_RESOURCES_BADGERS_AUDIENCE", "Compliance:Authentication:Resources:Badgers:Audience"),
            ("COMPLIANCE_AUTHENTICATION_RESOURCES_BADGERS_REQUIRE_HTTPS_METADATA", "Compliance:Authentication:Resources:Badgers:RequireHttpsMetadata"),
            ("COMPLIANCE_EMAIL_DELIVERY_MODE", "Compliance:EmailDelivery:Mode"),
            ("COMPLIANCE_EMAIL_DELIVERY_FROM_ADDRESS", "Compliance:EmailDelivery:FromAddress"),
            ("COMPLIANCE_EMAIL_DELIVERY_SMTP_HOST", "Compliance:EmailDelivery:Smtp:Host"),
            ("COMPLIANCE_EMAIL_DELIVERY_SMTP_PORT", "Compliance:EmailDelivery:Smtp:Port"),
            ("COMPLIANCE_EMAIL_DELIVERY_SMTP_FROM_ADDRESS", "Compliance:EmailDelivery:Smtp:FromAddress"),
            ("COMPLIANCE_EMAIL_DELIVERY_SMTP_USERNAME", "Compliance:EmailDelivery:Smtp:Username"),
            ("COMPLIANCE_EMAIL_DELIVERY_SMTP_PASSWORD", "Compliance:EmailDelivery:Smtp:Password"),
            ("COMPLIANCE_EMAIL_DELIVERY_ACTIVE_TOKEN_KEY_ID", "Compliance:EmailDelivery:ActiveTokenKeyId"),
            ("COMPLIANCE_WORK_DIGEST_APPLICATION_ORIGIN", "Compliance:WorkDigest:ApplicationOrigin"),
            ("COMPLIANCE_WORK_DIGEST_CLIENT_WORK_ITEM_ROUTE_TEMPLATE", "Compliance:WorkDigest:ClientWorkItemRouteTemplate"),
            ("COMPLIANCE_WORK_DIGEST_MAXIMUM_ATTEMPTS", "Compliance:WorkDigest:MaximumAttempts"),
            ("COMPLIANCE_WORK_DIGEST_RETRY_DELAY_SECONDS", "Compliance:WorkDigest:RetryDelaySeconds"),
            ("COMPLIANCE_WORK_DIGEST_RETRY_WINDOW_HOURS", "Compliance:WorkDigest:RetryWindowHours"),
            ("COMPLIANCE_WORK_DIGEST_ATTEMPT_LEASE_SECONDS", "Compliance:WorkDigest:AttemptLeaseSeconds"),
            ("COMPLIANCE_WORK_DIGEST_POLL_INTERVAL_SECONDS", "Compliance:WorkDigest:PollIntervalSeconds"),
            ("ARTIFACTS_LOCAL_CONTENT_ROOT", "Artifacts:LocalContentRoot"),
            ("ARTIFACTS_LOCAL_DELIVERY_KEY", "Artifacts:LocalDeliveryKey"),
            ("PROTECTED_RESPONSES_ACTIVE_KEY_VERSION_ID", "ProtectedResponses:ActiveKeyVersionId"),
            ("COMPLIANCE_APPLICATIONS_GOVERNED_DECLARATIONS_ENABLED", "Compliance:Applications:GovernedDeclarationsEnabled"),
            ("COMPLIANCE_APPLICATIONS_GOVERNED_REVISIONS_ENABLED", "Compliance:Applications:GovernedRevisionsEnabled"),
            ("COMPLIANCE_CONTROLS_DISCARD_ENABLED", "Compliance:Controls:DiscardEnabled"),
            ("COMPLIANCE_CONTROLS_ACTIVATION_ENABLED", "Compliance:Controls:ActivationEnabled"),
            ("COMPLIANCE_CONTROLS_LIFECYCLE_ENABLED", "Compliance:Controls:LifecycleEnabled"),
            ("COMPLIANCE_PROFESSIONAL_AUTHORITY_ISSUER", "Compliance:ProfessionalAuthority:Issuer"),
            ("COMPLIANCE_PROFESSIONAL_AUTHORITY_AUDIENCE", "Compliance:ProfessionalAuthority:Audience"),
            ("COMPLIANCE_PROFESSIONAL_AUTHORITY_KEY_ID", "Compliance:ProfessionalAuthority:KeyId"),
            ("COMPLIANCE_PROFESSIONAL_AUTHORITY_PUBLIC_KEY_BASE64", "Compliance:ProfessionalAuthority:PublicKeyBase64"),
            ("COMPLIANCE_PROFESSIONAL_AUTHORITY_MAXIMUM_ASSERTION_LIFETIME_SECONDS", "Compliance:ProfessionalAuthority:MaximumAssertionLifetimeSeconds"),
        ];

        public override void Load()
        {
            var environment = supplied ?? Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
                .ToDictionary(entry => (string)entry.Key, entry => entry.Value?.ToString(), StringComparer.Ordinal);
            var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var (variable, key) in Aliases)
                if (environment.TryGetValue(variable, out var value))
                    data[key] = value;

            const string operators = "PLATFORM_OPERATORS_USER_IDS_";
            foreach (var (name, value) in environment)
                if (name.StartsWith(operators, StringComparison.Ordinal) && IsIndex(name[operators.Length..]))
                    data[$"PlatformOperators:UserIds:{name[operators.Length..]}"] = value;

            AddKeys(environment, data, "COMPLIANCE_EMAIL_DELIVERY_TOKEN_KEY_ID_",
                "COMPLIANCE_EMAIL_DELIVERY_TOKEN_KEY_VALUE_", "Compliance:EmailDelivery:TokenKeys:");
            AddKeys(environment, data, "PROTECTED_RESPONSES_KEY_VERSION_ID_",
                "PROTECTED_RESPONSES_KEY_VALUE_", "ProtectedResponses:Keys:");
            Data = data;
        }

        static void AddKeys(IReadOnlyDictionary<string, string?> environment, Dictionary<string, string?> data,
            string keyId, string keyValue, string target)
        {
            foreach (var (name, value) in environment)
            {
                if (!name.StartsWith(keyId, StringComparison.Ordinal) || !IsIndex(name[keyId.Length..]))
                    continue;
                var index = name[keyId.Length..];
                if (string.IsNullOrWhiteSpace(value) || value.Contains(':') ||
                    !environment.TryGetValue(keyValue + index, out var secret) || string.IsNullOrWhiteSpace(secret))
                    throw new InvalidOperationException($"Key pair {keyId}{index} must provide an ID and value.");
                if (!data.TryAdd(target + value, secret))
                    throw new InvalidOperationException($"Key IDs for {target} must be distinct ignoring case.");
            }
            foreach (var name in environment.Keys.Where(name => name.StartsWith(keyValue, StringComparison.Ordinal)))
            {
                var index = name[keyValue.Length..];
                if (IsIndex(index) && !environment.ContainsKey(keyId + index))
                    throw new InvalidOperationException($"Key pair {keyId}{index} must provide an ID and value.");
            }
        }

        static bool IsIndex(string value) => value.Length > 0 && value.All(char.IsAsciiDigit);
    }
}
