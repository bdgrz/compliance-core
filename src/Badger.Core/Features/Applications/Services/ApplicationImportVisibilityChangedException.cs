using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Applications.Services;

sealed class ApplicationImportVisibilityChangedException()
    : Exception("Application import visibility changed; restart paging.");
