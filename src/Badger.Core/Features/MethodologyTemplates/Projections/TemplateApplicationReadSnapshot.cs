using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Models;
namespace Badger.Features.MethodologyTemplates.Projections;

/// <summary>An exact source-backed application read, separate from the compact mutation owner.</summary>
public sealed record TemplateApplicationReadSnapshot(TemplateApplication Owner, TemplateApplicationView? View);
