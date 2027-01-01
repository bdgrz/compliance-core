using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>Registered staff records ordered by staff member id; each record carries its own revision.</summary>
public sealed record FirmStaffDirectoryView(IReadOnlyList<FirmStaffMemberView> Staff);
