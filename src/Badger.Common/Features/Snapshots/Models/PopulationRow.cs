using System.Text.Json;
namespace Badger.Features.Snapshots.Models;

public sealed record PopulationRow(string Key, JsonElement Content);
