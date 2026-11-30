using Fgvm.Environment;
using Fgvm.Error;

namespace Fgvm.Godot.Export;

internal sealed class ExportManifestPath
{
    private readonly StringComparison _comparison;

    private ExportManifestPath(string fullPath, OS hostOS)
    {
        FullPath = fullPath;
        _comparison = hostOS is OS.Windows or OS.MacOS
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
    }

    internal string FullPath { get; }

    internal static ExportManifestPath Resolve(string projectRoot,
        string path,
        IReadOnlyList<PlannedExportTarget> targets,
        OS hostOS
    )
    {
        var manifestPath = new ExportManifestPath(Path.GetFullPath(Path.Combine(projectRoot, path)), hostOS);
        string[] projectFiles = ["project.godot", ExportPresetCatalog.FileName, ".fgvm-version"];
        if (projectFiles.Any(file => manifestPath.Overlaps(Path.Combine(projectRoot, file))))
        {
            throw new ConfigurationException(
                $"Manifest path '{manifestPath.FullPath}' conflicts with a project file. Choose another manifest path.");
        }

        foreach (var target in targets)
        {
            if (manifestPath.Overlaps(target.ClaimedPath))
            {
                throw new ConfigurationException(
                    $"Manifest path '{manifestPath.FullPath}' conflicts with export preset '{target.Preset}'. Choose another manifest path.");
            }
        }

        return manifestPath;
    }

    internal bool IsWithinSharedOutput(IReadOnlyList<PlannedExportTarget> targets) =>
        targets.Any(target => !target.OwnsArtifactPath && IsWithin(target.ArtifactPath));

    internal bool IsWithin(string directory) => ExportPlanner.IsSameOrNested(directory, FullPath, _comparison);

    internal bool Overlaps(string path) => ExportPlanner.PathsOverlap(FullPath, path, _comparison);
}
