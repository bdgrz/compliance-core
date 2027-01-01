using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>The practice a firm-staff engagement assignment serves (M0-D26).</summary>
public enum EngagementPractice
{
    Advisory,
    Attest,
}
