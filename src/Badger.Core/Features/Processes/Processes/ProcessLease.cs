using Badger.Features.AccessControl.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Processes.Processes;

/// <summary>Worker lease on a record. It only steers which worker resumes; expiry never releases authority.</summary>
public sealed record ProcessLease(string Worker, DateTimeOffset Until);
