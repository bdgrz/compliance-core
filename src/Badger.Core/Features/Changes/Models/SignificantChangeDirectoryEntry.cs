using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Services;
using Badger.Features.Programs.Readers;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Changes.Models;

/// <summary>Bounded discovery authority; current details are read from the exact native source.</summary>
public sealed record SignificantChangeDirectoryEntry(Uuid TenantId, Uuid ProgramId, Uuid SignificantChangeId,
    long NativeSequence, SignificantChangeAuthorityHeader Header);
