using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fgvm.Cli.ViewModels;

internal readonly record struct ExportTargetView(
    [property: JsonPropertyName("preset")]
    string Preset,
    [property: JsonPropertyName("platform")]
    string Platform,
    [property: JsonPropertyName("mode")]
    string Mode,
    [property: JsonPropertyName("kind")]
    string Kind,
    [property: JsonPropertyName("path")]
    string Path
);

internal readonly record struct ExportManifestView(
    [property: JsonPropertyName("manifestVersion")]
    int ManifestVersion,
    [property: JsonPropertyName("runId")]
    Guid RunId,
    [property: JsonPropertyName("godot")]
    string Godot,
    [property: JsonPropertyName("targets")]
    IReadOnlyList<ExportTargetView> Targets
) : IJsonView<ExportManifestView>
{
    internal const int CurrentVersion = 1;

    internal static bool MatchesFormat(Stream input)
    {
        try
        {
            return JsonSerializer.Deserialize(input, JsonViewSerializerContext.Default.ExportManifestView) is
                { ManifestVersion: > 0, RunId: var runId, Godot.Length: > 0, Targets.Count: > 0 } && runId != Guid.Empty;
        }
        catch (Exception exception) when (exception is JsonException or IOException)
        {
            return false;
        }
    }
}
