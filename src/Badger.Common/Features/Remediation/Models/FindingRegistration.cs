using Cntryl.Portia;
namespace Badger.Features.Remediation.Models;

public sealed record FindingRegistration(Uuid FindingId, long Revision);
