using System.Net.Mail;
using System.Text;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.UserIdentities.Services;

static class EmailAddresses
{
    public static bool TryNormalize(string? value, out string normalized)
    {
        normalized = value?.Trim().Normalize(NormalizationForm.FormKC).ToLowerInvariant() ?? string.Empty;
        if (normalized.Length is 0 or > 254)
        {
            return false;
        }

        try
        {
            var parsed = new MailAddress(normalized);
            return string.Equals(parsed.Address, normalized, StringComparison.Ordinal) &&
                   normalized.Contains('@', StringComparison.Ordinal);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
