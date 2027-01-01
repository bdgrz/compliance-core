using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Events;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Evaluations.Services;

/// <summary>The schemas of the immutable content that evaluation facts and first responses reference.</summary>
static class ControlEvaluationContent
{
    /// <summary>The complete frozen procedure of a start.</summary>
    public const string StepsSchema = "ControlEvaluationStarted.StepsManifest.v1";

    /// <summary>The complete list of retested deviation ids of a start.</summary>
    public const string RetestDeviationsSchema = "ControlEvaluationStarted.RetestOfDeviationIdsManifest.v1";

    /// <summary>The result of one step with its complete inspected items.</summary>
    public const string ResultSchema = "ControlEvaluationStepRecorded.ResultContent.v1";

    /// <summary>The deviation a not_met step raised.</summary>
    public const string DeviationSchema = "ControlEvaluationStepRecorded.DeviationContent.v1";

    /// <summary>The complete submitted round.</summary>
    public const string SubmissionSchema = "ControlEvaluationSubmitted.SubmissionContent.v1";

    /// <summary>The complete review decision.</summary>
    public const string ReviewSchema = "ControlEvaluationReviewed.ReviewContent.v1";

    /// <summary>The evaluation view an operation returns.</summary>
    public const string ViewSchema = "ControlEvaluation.View.v1";
}
