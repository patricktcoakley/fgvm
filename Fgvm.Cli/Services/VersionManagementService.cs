using System.Security;
using Fgvm.Cli.Error;
using Fgvm.Cli.Prompts;
using Fgvm.Environment;
using Fgvm.Error;
using Fgvm.Godot;
using Fgvm.Progress;
using Fgvm.Services;
using Fgvm.Types;
using Microsoft.Extensions.Logging;
using Spectre.Console;


namespace Fgvm.Cli.Services;

/// <summary>
///     Service interface for managing Godot version operations
/// </summary>
public interface IVersionManagementService
{
    /// <summary>
    ///     Gets the host system for accessing system information
    /// </summary>
    IHostSystem HostSystem { get; }

    /// <summary>
    ///     Resolves the appropriate Godot version for launching in the current directory.
    ///     Handles project-specific version detection, compatibility checking, and automatic installation prompts.
    /// </summary>
    /// <param name="forceInteractive">Force interactive selection even if project version is detected</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Version resolution result containing execution path and working directory, or failure status</returns>
    /// <exception cref="OperationCanceledException">Thrown when version resolution is canceled.</exception>
    Task<Result<VersionResolutionOutcome, VersionResolutionError>> ResolveVersionForLaunchAsync(bool forceInteractive = false,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    ///     Resolves version for launching using only explicit .fgvm-version files (not project.godot auto-detection)
    /// </summary>
    /// <param name="forceInteractive">Force interactive selection even if .fgvm-version file is found</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Version resolution result containing execution path and working directory, or failure status</returns>
    /// <exception cref="OperationCanceledException">Thrown when version resolution is canceled.</exception>
    Task<Result<VersionResolutionOutcome, VersionResolutionError>> ResolveVersionForLaunchExplicitAsync(bool forceInteractive = false,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    ///     Resolves the effective Godot version for the current directory without side effects.
    ///     Checks explicit `.fgvm-version` files first, then falls back to the global default.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The resolved version, or a typed resolution error.</returns>
    /// <exception cref="OperationCanceledException">Thrown when version resolution is canceled.</exception>
    Task<Result<VersionResolutionOutcome.Found, VersionResolutionError>> ResolveEffectiveVersionAsync(CancellationToken cancellationToken =
        default
    );

    /// <summary>
    ///     Resolves a query against installed Godot versions without side effects.
    ///     When no query is supplied, this returns the effective project/default version.
    /// </summary>
    /// <param name="query">Installed version query arguments.</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The resolved installed version, or a typed resolution error.</returns>
    /// <exception cref="OperationCanceledException">Thrown when version resolution is canceled.</exception>
    Task<Result<VersionResolutionOutcome.Found, VersionResolutionError>> ResolveInstalledVersionAsync(string[] query,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    ///     Sets the global Godot version in the installation registry and refreshes launch artifacts.
    /// </summary>
    /// <param name="query">Version query to search for</param>
    /// <param name="forceInteractive">Force interactive selection from installed versions</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The release that was set</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when installed versions cannot be read or no version can be
    ///     selected.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when interactive selection is canceled.</exception>
    Task<Release> SetGlobalVersionAsync(string[] query, bool forceInteractive = false, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Resolves an interactive version selection to a version resolution result.
    /// </summary>
    /// <param name="selection">The version selection from interactive prompt</param>
    /// <returns>Version resolution result</returns>
    Result<VersionResolutionOutcome, VersionResolutionError> ResolveInteractiveVersion(string selection);

    /// <summary>
    ///     Resolves the version a project should build with, installing it when necessary, without
    ///     creating or updating the `.fgvm-version` file.
    /// </summary>
    /// <param name="query">Version query arguments, or null to detect from the project.</param>
    /// <param name="forceInteractive">Force interactive selection.</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <param name="outputConsole">Console for preparation status and prompts, or null to use standard output.</param>
    /// <returns>The resolved release.</returns>
    Task<Release> PrepareLocalVersionAsync(string[]? query = null,
        bool forceInteractive = false,
        IAnsiConsole? outputConsole = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    ///     Sets the local project version by managing the `.fgvm-version` file.
    ///     Handles project detection, installation if needed, and file creation/updates.
    /// </summary>
    /// <param name="query">Version query to search for (null for auto-detection)</param>
    /// <param name="forceInteractive">Force interactive selection from installed versions</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The release that was set</returns>
    /// <exception cref="ArgumentException">Thrown when a requested version query cannot be resolved during installation.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when project information, installed versions, installation state, or
    ///     `.fgvm-version` writes cannot continue.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when interactive selection or installation is canceled.</exception>
    Task<Release> SetLocalVersionAsync(string[]? query = null,
        bool forceInteractive = false,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    ///     Finds or installs a compatible version for the given project requirements.
    /// </summary>
    /// <param name="projectVersion">The version specified in the project</param>
    /// <param name="isDotNet">Whether the project uses .NET</param>
    /// <param name="promptForInstallation">Whether to prompt user for automatic installation if not found</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The compatible-version outcome, or a typed acquisition error.</returns>
    /// <exception cref="OperationCanceledException">Thrown when installation or interactive confirmation is canceled.</exception>
    Task<Result<CompatibleVersionOutcome, CompatibleVersionError>> FindOrInstallCompatibleVersionAsync(string projectVersion,
        bool isDotNet,
        bool promptForInstallation = true,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    ///     Creates or updates a `.fgvm-version` file in the specified directory.
    /// </summary>
    /// <param name="version">The version to write to the file</param>
    /// <param name="directory">The directory to create the file in (null for current directory)</param>
    /// <exception cref="InvalidOperationException">Thrown when the `.fgvm-version` file cannot be written.</exception>
    void CreateOrUpdateVersionFile(string version, string? directory = null);
}

/// <summary>
///     Service for managing Godot version operations including resolution, installation, and configuration
/// </summary>
public class VersionManagementService(
    IHostSystem hostSystem,
    IReleaseManager releaseManager,
    IInstallationRegistry installationRegistry,
    IInstallationService installationService,
    IInstallationOrchestrator installationOrchestrator,
    IPathService pathService,
    IProjectManager projectManager,
    IAnsiConsole console,
    DiagnosticConsole diagnostics,
    ILogger<VersionManagementService> logger
) : IVersionManagementService
{
    /// <inheritdoc />
    public IHostSystem HostSystem => hostSystem;

    /// <inheritdoc />
    public async Task<Result<VersionResolutionOutcome, VersionResolutionError>> ResolveVersionForLaunchAsync(bool forceInteractive = false,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var installed = ListInstallations();

            if (forceInteractive)
            {
                return new Result<VersionResolutionOutcome, VersionResolutionError>.Success(
                    new VersionResolutionOutcome.InteractiveRequired(installed));
            }

            // An explicit .fgvm-version is a pin; project.godot remains a compatibility request
            if (FindExplicitProjectInfo() is { } explicitProjectInfo)
            {
                return await ResolveProjectVersionAsync(explicitProjectInfo, installed, exact: true, cancellationToken);
            }

            var projectInfo = FindProjectInfo();

            if (projectInfo is not null)
            {
                return await ResolveProjectVersionAsync(projectInfo, installed, exact: false, cancellationToken);
            }

            return ResolveDefaultVersion();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Error resolving version for launch");
            diagnostics.MarkupLine(Messages.ErrorResolvingVersion);
            return new Result<VersionResolutionOutcome, VersionResolutionError>.Failure(
                new VersionResolutionError.Failed($"Error resolving version for launch: {e.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<VersionResolutionOutcome, VersionResolutionError>> ResolveVersionForLaunchExplicitAsync(bool forceInteractive =
            false,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var installed = ListInstallations();

            if (forceInteractive)
            {
                return new Result<VersionResolutionOutcome, VersionResolutionError>.Success(
                    new VersionResolutionOutcome.InteractiveRequired(installed));
            }

            // Check for explicit .fgvm-version file only (not project.godot auto-detection)
            var projectInfo = FindExplicitProjectInfo();

            if (projectInfo is not null)
            {
                return await ResolveProjectVersionAsync(projectInfo, installed, exact: true, cancellationToken);
            }

            return ResolveDefaultVersion();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Error resolving version for launch");
            diagnostics.MarkupLine(Messages.ErrorResolvingVersion);
            return new Result<VersionResolutionOutcome, VersionResolutionError>.Failure(
                new VersionResolutionError.Failed($"Error resolving explicit version for launch: {e.Message}"));
        }
    }

    /// <inheritdoc />
    public Task<Result<VersionResolutionOutcome.Found, VersionResolutionError>> ResolveEffectiveVersionAsync(
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var installed = ListInstallations();
            var projectInfo = FindExplicitProjectInfo();

            if (projectInfo is not null)
            {
                var projectVersion = projectInfo.ReleaseNameWithRuntime;
                var matchingVersion = TryFindInstalledProjectVersion(projectVersion, projectInfo.IsDotNet, installed, exact: true);

                if (matchingVersion is null)
                {
                    return Task.FromResult<Result<VersionResolutionOutcome.Found, VersionResolutionError>>(
                        new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Failure(
                            new VersionResolutionError.NotFound(projectVersion)));
                }

                return Task.FromResult(CreateQuietVersionResolution(matchingVersion, true));
            }

            return Task.FromResult(ResolveDefaultVersionQuietly());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Error resolving effective version");
            return Task.FromResult<Result<VersionResolutionOutcome.Found, VersionResolutionError>>(
                new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Failure(
                    new VersionResolutionError.Failed($"Error resolving effective version: {e.Message}")));
        }
    }

    /// <inheritdoc />
    public async Task<Result<VersionResolutionOutcome.Found, VersionResolutionError>> ResolveInstalledVersionAsync(string[] query,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (query.Length == 0)
            {
                return await ResolveEffectiveVersionAsync(cancellationToken);
            }

            var installed = ListInstallations().ToArray();
            var queryText = string.Join(" ", query);
            var exactInstalledMatch = query.Length == 1
                ? installed.FirstOrDefault(version => string.Equals(version, query[0], StringComparison.OrdinalIgnoreCase))
                : null;

            if (exactInstalledMatch is not null)
            {
                return CreateQuietVersionResolution(exactInstalledMatch, false);
            }

            var installedReleaseNames = GetInstalledReleaseNames(installed);
            return releaseManager.ResolveReleaseQuery(query, installedReleaseNames) switch
            {
                Result<Release, QueryError>.Success(var release) when installed.Contains(
                        release.ReleaseNameWithRuntime,
                        StringComparer.OrdinalIgnoreCase) =>
                    CreateQuietVersionResolution(release.ReleaseNameWithRuntime, false),
                Result<Release, QueryError>.Success =>
                    new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Failure(
                        new VersionResolutionError.NotFound(queryText)),
                Result<Release, QueryError>.Failure(QueryError.NotFound notFound) =>
                    new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Failure(
                        new VersionResolutionError.NotFound(notFound.Query)),
                Result<Release, QueryError>.Failure(var error) =>
                    new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Failure(
                        new VersionResolutionError.Failed(GetQueryErrorMessage(error, query))),
                _ => throw new InvalidOperationException("Unexpected Result type")
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Error resolving installed version");
            return new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Failure(
                new VersionResolutionError.Failed($"Error resolving installed version: {e.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Release> SetGlobalVersionAsync(string[] query,
        bool forceInteractive = false,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var installed = ListInstallations().ToArray();
            if (installed.Length == 0)
            {
                logger.LogWarning("Tried to set a version when there were none installed.");
                throw new ArgumentException(Messages.NoInstallationsFound);
            }

            if ((forceInteractive || query.Length == 0) && !console.Profile.Capabilities.Interactive)
            {
                throw new ArgumentException(Messages.VersionQueryRequiredInNonInteractiveShell("fgvm set"));
            }

            var versionToSet = forceInteractive || query.Length == 0
                // Drop to prompt when query is empty or interactive mode is forced
                ? await Set.ShowSetVersionPrompt(installed, console, cancellationToken)
                // Try to find the first release that matches the query or throw
                : releaseManager.FilterReleasesByQuery(query, installed).FirstOrDefault()
                  ?? throw new ArgumentException($"Unable to find Godot release with query `{string.Join(" ", query)}`");

            var godotRelease = CreateRelease(versionToSet);
            var installation = FindInstallation(versionToSet);

            if (installationRegistry.SetDefault(installation.Key) is Result<Unit, InstallationRegistryError>.Failure(var defaultError))
            {
                throw new InvalidOperationException($"Unable to set default installation: {defaultError}");
            }

            var fgvmExecutablePath = Path.GetFullPath(System.Environment.ProcessPath ?? System.Environment.GetCommandLineArgs().First());
            if (hostSystem.EnsureShim(fgvmExecutablePath) is Result<Unit, ShimError>.Failure(var shimError))
            {
                logger.LogWarning("Failed to update shim: {ShimError}", shimError);
            }

            var symlinkTargetPath = Path.Combine(pathService.RootPath, installation.RelativePath);
            symlinkTargetPath = Path.Combine(symlinkTargetPath, godotRelease.ExecName);
            if (hostSystem.CreateOrOverwriteShortcut(symlinkTargetPath) is Result<Unit, SymlinkError>.Failure(var symlinkError))
            {
                logger.LogWarning("Failed to refresh Godot symlink: {SymlinkError}", symlinkError);

                switch (symlinkError)
                {
                    case SymlinkError.PermissionDenied:
                        console.MarkupLine(Messages.SymlinkPermissionDenied);
                        return godotRelease;
                    case SymlinkError.UnsupportedOS(var os):
                        console.MarkupLine(Messages.SymlinkUnsupportedOS(os));
                        return godotRelease;
                    case SymlinkError.InvalidSymlink(var path, var target):
                        logger.LogWarning("Godot symlink {Path} appears invalid: {Target}", path, target);
                        return godotRelease;
                    case SymlinkError.RemoveFailed(var path):
                        logger.LogWarning("Unable to remove previous Godot symlink: {Path}", path);
                        return godotRelease;
                }
            }

            logger.LogInformation("Successfully set version to {ReleaseNameWithRuntime}.", godotRelease.ReleaseNameWithRuntime);
            console.MarkupLine(Messages.SuccessfullySetVersion(godotRelease.ReleaseNameWithRuntime));

            return godotRelease;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Error setting a version: {Message}", e.Message);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<Release> PrepareLocalVersionAsync(string[]? query = null,
        bool forceInteractive = false,
        IAnsiConsole? outputConsole = null,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var installed = ListInstallations().ToArray();
            return CreateRelease(await DetermineVersionToSetAsync(
                query,
                forceInteractive,
                installed,
                outputConsole ?? console,
                cancellationToken));
        }
        catch (Exception e)
        {
            logger.LogError(e, "Error preparing the project version: {Message}", e.Message);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<Release> SetLocalVersionAsync(string[]? query = null,
        bool forceInteractive = false,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var godotRelease = await PrepareLocalVersionAsync(
                query,
                forceInteractive,
                cancellationToken: cancellationToken);

            var versionFilePath = Path.Combine(Directory.GetCurrentDirectory(), ".fgvm-version");
            var fileExists = hostSystem.FileExists(versionFilePath) is Result<bool, FileOperationError>.Success { Value: true };

            // Create or update the `.fgvm-version` file
            CreateOrUpdateVersionFile(godotRelease.ReleaseNameWithRuntime);

            logger.LogInformation("Successfully set local version to {ReleaseNameWithRuntime}.", godotRelease.ReleaseNameWithRuntime);
            console.MarkupLine(fileExists ? Messages.UpdatedVersionFile : Messages.CreatedVersionFile);

            return godotRelease;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Error setting local version: {Message}", e.Message);
            throw;
        }
    }

    /// <inheritdoc />
    public Task<Result<CompatibleVersionOutcome, CompatibleVersionError>> FindOrInstallCompatibleVersionAsync(string projectVersion,
        bool isDotNet,
        bool promptForInstallation = true,
        CancellationToken cancellationToken = default
    ) => FindOrInstallProjectVersionAsync(projectVersion, isDotNet, promptForInstallation, exact: false, cancellationToken);

    private async Task<Result<CompatibleVersionOutcome, CompatibleVersionError>> FindOrInstallProjectVersionAsync(string projectVersion,
        bool isDotNet,
        bool promptForInstallation,
        bool exact,
        CancellationToken cancellationToken
    )
    {
        try
        {
            IReadOnlyList<string> installed;
            switch (installationRegistry.ListInstallations())
            {
                case Result<IReadOnlyList<Installation>, InstallationRegistryError>.Success(var installations):
                    installed = installations.Select(installation => installation.ReleaseNameWithRuntime).ToArray();
                    break;
                case Result<IReadOnlyList<Installation>, InstallationRegistryError>.Failure(var error):
                    return new Result<CompatibleVersionOutcome, CompatibleVersionError>.Failure(
                        new CompatibleVersionError.RegistryFailed(error));
                default:
                    throw new InvalidOperationException("Unexpected Result type");
            }

            // Explicit pins require identity; project.godot versions allow compatibility matching
            if (TryFindInstalledProjectVersion(projectVersion, isDotNet, installed, exact) is { } matchingVersion)
            {
                return new Result<CompatibleVersionOutcome, CompatibleVersionError>.Success(
                    new CompatibleVersionOutcome.Found(matchingVersion));
            }

            // No matching version found, prompt only when requested
            if (promptForInstallation && !await PromptForInstallationAsync(projectVersion, isDotNet, cancellationToken))
            {
                return new Result<CompatibleVersionOutcome, CompatibleVersionError>.Success(
                    new CompatibleVersionOutcome.Declined());
            }

            console.MarkupLine(Messages.InstallingAutoDetected(projectVersion, isDotNet ? " (.NET)" : ""));

            // Build the query for installation - strip any existing runtime suffix and use isDotNet to determine correct runtime
            var versionWithoutRuntime = projectVersion switch
            {
                _ when projectVersion.EndsWith("-mono") => projectVersion[..^5],
                _ when projectVersion.EndsWith("-standard") => projectVersion[..^9],
                _ => projectVersion
            };

            string[] installQuery = (exact, isDotNet) switch
            {
                (true, _) => [projectVersion],
                (false, true) => [versionWithoutRuntime, "mono"],
                _ => [versionWithoutRuntime]
            };

            var installationResult = await installationOrchestrator.InstallAsync(
                installQuery, cancellationToken: cancellationToken);

            InstallationOutcome installOutcome;
            switch (installationResult)
            {
                case Result<InstallationOutcome, InstallationError>.Success(var outcome):
                    installOutcome = outcome;
                    break;
                case Result<InstallationOutcome, InstallationError>.Failure(var error):
                    return new Result<CompatibleVersionOutcome, CompatibleVersionError>.Failure(
                        new CompatibleVersionError.InstallationFailed(error));
                default:
                    throw new InvalidOperationException("Unexpected Result type");
            }

            var installedVersion = installOutcome switch
            {
                InstallationOutcome.NewInstallation(var name, _, _) => name,
                InstallationOutcome.AlreadyInstalled(var name) => name,
                _ => throw new InvalidOperationException(Messages.UnknownInstallationOutcome)
            };

            // Re-check for a matching version after installation
            switch (installationRegistry.ListInstallations())
            {
                case Result<IReadOnlyList<Installation>, InstallationRegistryError>.Success(var installations):
                    installed = installations.Select(installation => installation.ReleaseNameWithRuntime).ToArray();
                    break;
                case Result<IReadOnlyList<Installation>, InstallationRegistryError>.Failure(var error):
                    return new Result<CompatibleVersionOutcome, CompatibleVersionError>.Failure(
                        new CompatibleVersionError.RegistryFailed(error));
                default:
                    throw new InvalidOperationException("Unexpected Result type");
            }

            return FindInstalledProjectVersionResult(projectVersion, isDotNet, installed, exact) switch
            {
                Result<string, CompatibilityError>.Success(var version) =>
                    new Result<CompatibleVersionOutcome, CompatibleVersionError>.Success(
                        new CompatibleVersionOutcome.Installed(version)),
                Result<string, CompatibilityError>.Failure(var error) =>
                    new Result<CompatibleVersionOutcome, CompatibleVersionError>.Failure(
                        new CompatibleVersionError.ResolutionFailed(projectVersion, installedVersion, error)),
                _ => throw new InvalidOperationException("Unexpected Result type")
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Error finding or installing compatible version {ProjectVersion}", projectVersion);
            return new Result<CompatibleVersionOutcome, CompatibleVersionError>.Failure(
                new CompatibleVersionError.Unexpected(e.Message));
        }
    }

    /// <inheritdoc />
    public void CreateOrUpdateVersionFile(string version, string? directory = null)
    {
        if (projectManager.CreateVersionFile(version, directory) is Result<Unit, ProjectError>.Failure)
        {
            throw new InvalidOperationException("Unable to write `.fgvm-version` file.");
        }
    }

    /// <inheritdoc />
    public Result<VersionResolutionOutcome, VersionResolutionError> ResolveInteractiveVersion(string selection)
    {
        if (releaseManager.CreateRelease(selection) is not Result<Release, ReleaseParseError>.Success(var godotRelease))
        {
            logger.LogError("Invalid Godot version selected: {Selection}", selection);
            diagnostics.MarkupLine($"[red]Invalid Godot version: {selection}[/]");
            return new Result<VersionResolutionOutcome, VersionResolutionError>.Failure(
                new VersionResolutionError.InvalidVersion(selection));
        }

        var (execPath, workingDirectory, installationKey) = GetExecutionPaths(godotRelease);
        return new Result<VersionResolutionOutcome, VersionResolutionError>.Success(
            new VersionResolutionOutcome.Found(execPath, workingDirectory, selection, false, installationKey));
    }

    private async Task<Result<VersionResolutionOutcome, VersionResolutionError>> ResolveProjectVersionAsync(Release projectRelease,
        List<string> installed,
        bool exact,
        CancellationToken cancellationToken
    )
    {
        var projectVersion = projectRelease.ReleaseNameWithRuntime;
        var versionQuery = exact ? projectVersion : projectRelease.Version;

        var matchingVersion = TryFindInstalledProjectVersion(versionQuery, projectRelease.IsDotNet, installed, exact);

        if (matchingVersion is not null)
        {
            return CreateVersionResolutionResult(matchingVersion, projectRelease, projectVersion, true);
        }

        logger.LogWarning("Project version {ProjectVersion} is not installed.", projectVersion);

        var resolutionResult = await FindOrInstallProjectVersionAsync(
            versionQuery, projectRelease.IsDotNet, promptForInstallation: true, exact, cancellationToken);

        string resolvedVersion;
        switch (resolutionResult)
        {
            case Result<CompatibleVersionOutcome, CompatibleVersionError>.Success(
                CompatibleVersionOutcome.Found(var foundVersion)):
                resolvedVersion = foundVersion;
                break;
            case Result<CompatibleVersionOutcome, CompatibleVersionError>.Success(
                CompatibleVersionOutcome.Installed(var installedVersion)):
                resolvedVersion = installedVersion;
                break;
            case Result<CompatibleVersionOutcome, CompatibleVersionError>.Success(CompatibleVersionOutcome.Declined):
                diagnostics.MarkupLine(Messages.ProjectVersionNotInstalled(projectVersion, projectRelease.RuntimeDisplaySuffix));
                diagnostics.MarkupLine(Messages.InstallationInstructions(projectVersion, projectRelease.IsDotNet, exact));
                return new Result<VersionResolutionOutcome, VersionResolutionError>.Failure(
                    new VersionResolutionError.NotFound(projectVersion));
            case Result<CompatibleVersionOutcome, CompatibleVersionError>.Failure(var error):
                diagnostics.MarkupLine(Messages.FailedToInstallProjectVersion(projectVersion, projectRelease.RuntimeDisplaySuffix));
                diagnostics.MarkupLine(Messages.ManualInstallInstructions(projectVersion, projectRelease.IsDotNet, exact));
                return new Result<VersionResolutionOutcome, VersionResolutionError>.Failure(
                    new VersionResolutionError.Failed(DescribeCompatibleVersionError(error)));
            default:
                throw new InvalidOperationException("Unexpected Result type");
        }

        if (releaseManager.CreateRelease(resolvedVersion) is not
            Result<Release, ReleaseParseError>.Success(var resolvedRelease))
        {
            diagnostics.MarkupLine(Messages.InstallationSucceededButNotFound);
            return new Result<VersionResolutionOutcome, VersionResolutionError>.Failure(
                new VersionResolutionError.Failed($"Installation succeeded but version {projectVersion} not found in installed list"));
        }

        var (execPath, workingDirectory, installationKey) = GetExecutionPaths(resolvedRelease);

        console.MarkupLine(
            Messages.SuccessfullyInstalledAndUsing(projectVersion, projectRelease.RuntimeDisplaySuffix, resolvedVersion));

        return new Result<VersionResolutionOutcome, VersionResolutionError>.Success(
            new VersionResolutionOutcome.Found(execPath, workingDirectory, resolvedVersion, true, installationKey));
    }

    private static string DescribeCompatibleVersionError(CompatibleVersionError error) => error switch
    {
        CompatibleVersionError.RegistryFailed(var registryError) =>
            $"Unable to read installed versions: {registryError}",
        CompatibleVersionError.InstallationFailed(var installationError) =>
            $"Failed to install a compatible version: {installationError}",
        CompatibleVersionError.ResolutionFailed(var projectVersion, var installedVersion, _) =>
            $"Installed {installedVersion}, but it is not compatible with {projectVersion}.",
        CompatibleVersionError.Unexpected(var reason) => reason,
        _ => "Unable to find or install a compatible version."
    };

    private Result<VersionResolutionOutcome, VersionResolutionError> ResolveDefaultVersion()
    {
        Installation installation;
        switch (installationRegistry.GetDefault())
        {
            case Result<Installation, InstallationRegistryError>.Failure(InstallationRegistryError.NotFound):
                logger.LogError("Tried to launch when no version is set.");
                diagnostics.MarkupLine(Messages.NoCurrentVersionSet);

                return new Result<VersionResolutionOutcome, VersionResolutionError>.Failure(
                    new VersionResolutionError.NotFound("No current version set"));
            case Result<Installation, InstallationRegistryError>.Failure(var error):
                return new Result<VersionResolutionOutcome, VersionResolutionError>.Failure(
                    new VersionResolutionError.Failed($"Unable to read default installation: {error}"));
            case Result<Installation, InstallationRegistryError>.Success(var value):
                installation = value;
                break;
            default:
                throw new InvalidOperationException("Unexpected Result type");
        }

        var release = CreateRelease(installation.ReleaseNameWithRuntime);
        var (execPath, workingDirectory) = GetExecutionPaths(release, installation);

        return new Result<VersionResolutionOutcome, VersionResolutionError>.Success(
            new VersionResolutionOutcome.Found(execPath, workingDirectory, installation.ReleaseNameWithRuntime, false, installation.Key));
    }

    private Result<VersionResolutionOutcome.Found, VersionResolutionError> ResolveDefaultVersionQuietly()
    {
        Installation installation;
        switch (installationRegistry.GetDefault())
        {
            case Result<Installation, InstallationRegistryError>.Failure(InstallationRegistryError.NotFound):
                return new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Failure(
                    new VersionResolutionError.NotFound("No current version set"));
            case Result<Installation, InstallationRegistryError>.Failure(var error):
                return new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Failure(
                    new VersionResolutionError.Failed($"Unable to read default installation: {error}"));
            case Result<Installation, InstallationRegistryError>.Success(var value):
                installation = value;
                break;
            default:
                throw new InvalidOperationException("Unexpected Result type");
        }

        var release = CreateRelease(installation.ReleaseNameWithRuntime);
        var (execPath, workingDirectory) = GetExecutionPaths(release, installation);

        return new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Success(
            new VersionResolutionOutcome.Found(execPath, workingDirectory, installation.ReleaseNameWithRuntime, false, installation.Key));
    }

    private Result<VersionResolutionOutcome.Found, VersionResolutionError> CreateQuietVersionResolution(string releaseNameWithRuntime,
        bool isProjectVersion
    )
    {
        if (releaseManager.CreateRelease(releaseNameWithRuntime) is not Result<Release, ReleaseParseError>.Success(var release))
        {
            return new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Failure(
                new VersionResolutionError.InvalidVersion(releaseNameWithRuntime));
        }

        var (execPath, workingDirectory, installationKey) = GetExecutionPaths(release);
        return new Result<VersionResolutionOutcome.Found, VersionResolutionError>.Success(
            new VersionResolutionOutcome.Found(execPath, workingDirectory, releaseNameWithRuntime, isProjectVersion, installationKey));
    }

    private Result<VersionResolutionOutcome, VersionResolutionError> CreateVersionResolutionResult(string compatibleVersion,
        Release projectRelease,
        string projectVersion,
        bool isProjectVersion = false
    )
    {
        if (releaseManager.CreateRelease(compatibleVersion) is not Result<Release, ReleaseParseError>.Success(var projectGodotRelease))
        {
            logger.LogError("Invalid project version: {CompatibleVersion}", compatibleVersion);
            diagnostics.MarkupLine(Messages.InvalidProjectVersion(compatibleVersion));
            return new Result<VersionResolutionOutcome, VersionResolutionError>.Failure(
                new VersionResolutionError.InvalidVersion(compatibleVersion));
        }

        var (execPath, workingDirectory, installationKey) = GetExecutionPaths(projectGodotRelease);

        console.MarkupLine(Messages.UsingProjectVersion(projectVersion, projectRelease.RuntimeDisplaySuffix, compatibleVersion));
        return new Result<VersionResolutionOutcome, VersionResolutionError>.Success(
            new VersionResolutionOutcome.Found(execPath, workingDirectory, compatibleVersion, isProjectVersion, installationKey));
    }

    private (string execPath, string workingDirectory, string installationKey) GetExecutionPaths(Release release)
    {
        var installation = FindInstallation(release.ReleaseNameWithRuntime);
        var (execPath, workingDirectory) = GetExecutionPaths(release, installation);
        return (execPath, workingDirectory, installation.Key);
    }

    private (string execPath, string workingDirectory) GetExecutionPaths(Release release, Installation installation)
    {
        var workingDirectory = Path.Combine(pathService.RootPath, installation.RelativePath);
        release = release with { PlatformString = installation.Target };
        var execPath = Path.Combine(workingDirectory, release.ExecName);

        // Handle macOS app bundles by pointing to the actual executable inside
        if (execPath.EndsWith(".app", StringComparison.Ordinal))
        {
            execPath = Path.Combine(execPath, "Contents", "MacOS", "Godot");
        }

        return (execPath, workingDirectory);
    }

    private List<string> ListInstallations() =>
        installationRegistry.ListInstallations() switch
        {
            Result<IReadOnlyList<Installation>, InstallationRegistryError>.Success(var installations) =>
                installations.Select(installation => installation.ReleaseNameWithRuntime).ToList(),
            Result<IReadOnlyList<Installation>, InstallationRegistryError>.Failure =>
                throw new InvalidOperationException("Unable to read installed Godot versions."),
            _ => throw new InvalidOperationException("Unexpected Result type")
        };

    private Installation FindInstallation(string releaseNameWithRuntime) =>
        installationRegistry.FindByReleaseName(releaseNameWithRuntime) switch
        {
            Result<Installation, InstallationRegistryError>.Success(var installation) => installation,
            Result<Installation, InstallationRegistryError>.Failure =>
                throw new InvalidOperationException($"Unable to find installed Godot version `{releaseNameWithRuntime}`."),
            _ => throw new InvalidOperationException("Unexpected Result type")
        };

    private Release? FindProjectInfo() =>
        projectManager.FindProjectInfo() switch
        {
            Result<ProjectLookup<Release>, ProjectError>.Success(ProjectLookup<Release>.Found(var release)) => release,
            Result<ProjectLookup<Release>, ProjectError>.Success => null,
            Result<ProjectLookup<Release>, ProjectError>.Failure =>
                throw new InvalidOperationException("Unable to read project version information."),
            _ => throw new InvalidOperationException("Unexpected Result type")
        };

    private Release? FindExplicitProjectInfo() =>
        projectManager.FindExplicitProjectInfo() switch
        {
            Result<ProjectLookup<Release>, ProjectError>.Success(ProjectLookup<Release>.Found(var release)) => release,
            Result<ProjectLookup<Release>, ProjectError>.Success => null,
            Result<ProjectLookup<Release>, ProjectError>.Failure(ProjectError.InvalidVersion(var version))
                when Release.TryParseTriplet($"{version}-standard") is { } release =>
                throw new ConfigurationException(
                    $"`.fgvm-version` requires a runtime: use `{release.ReleaseName}-standard` or `{release.ReleaseName}-mono`."),
            Result<ProjectLookup<Release>, ProjectError>.Failure(ProjectError.InvalidVersion(var version))
                when Release.TryParseTriplet(version) is null =>
                throw new ConfigurationException(
                    "`.fgvm-version` must contain a complete version-release-runtime triplet, such as `4.5-stable-standard` or `4.5-rc1-mono`."),
            Result<ProjectLookup<Release>, ProjectError>.Failure =>
                throw new InvalidOperationException("Unable to read `.fgvm-version` information."),
            _ => throw new InvalidOperationException("Unexpected Result type")
        };

    private Release CreateRelease(string version) =>
        releaseManager.CreateRelease(version) switch
        {
            Result<Release, ReleaseParseError>.Success(var release) => release,
            Result<Release, ReleaseParseError>.Failure => throw new InvalidOperationException(Messages.InvalidGodotVersion),
            _ => throw new InvalidOperationException("Unexpected Result type")
        };

    private Result<string, CompatibilityError> FindInstalledProjectVersionResult(string projectVersion,
        bool isDotNet,
        IEnumerable<string> installedVersions,
        bool exact
    )
    {
        if (!exact)
        {
            return releaseManager.FindCompatibleVersionResult(projectVersion, isDotNet, installedVersions);
        }

        return installedVersions.FirstOrDefault(version =>
            version.Equals(projectVersion, StringComparison.OrdinalIgnoreCase)) is { } version
            ? new Result<string, CompatibilityError>.Success(version)
            : new Result<string, CompatibilityError>.Failure(
                new CompatibilityError.NotFound(projectVersion, isDotNet));
    }

    private string? TryFindInstalledProjectVersion(string projectVersion,
        bool isDotNet,
        IEnumerable<string> installedVersions,
        bool exact
    ) => FindInstalledProjectVersionResult(projectVersion, isDotNet, installedVersions, exact) switch
    {
        Result<string, CompatibilityError>.Success(var version) => version,
        Result<string, CompatibilityError>.Failure => null,
        _ => throw new InvalidOperationException("Unexpected Result type")
    };

    private async Task<string> DetermineVersionToSetAsync(string[]? query,
        bool forceInteractive,
        string[] installed,
        IAnsiConsole outputConsole,
        CancellationToken cancellationToken
    )
    {
        if (query == null || query.Length == 0)
        {
            return await HandleAutoDetectionModeAsync(installed, forceInteractive, outputConsole, cancellationToken);
        }

        return await HandleQueryModeAsync(query, installed, outputConsole, cancellationToken);
    }


    private async Task<string> HandleAutoDetectionModeAsync(string[] installed,
        bool forceInteractive,
        IAnsiConsole outputConsole,
        CancellationToken cancellationToken
    )
    {
        if (!forceInteractive && FindExplicitProjectInfo() is { } explicitProjectInfo)
        {
            return await HandleProjectInfoAsync(
                explicitProjectInfo, installed, forceInteractive, outputConsole, exact: true, cancellationToken);
        }

        // With no explicit pin, project.godot provides a compatible-version request
        var projectInfo = FindProjectInfo();
        if (projectInfo is not null)
        {
            return await HandleProjectInfoAsync(projectInfo, installed, forceInteractive, outputConsole, exact: false, cancellationToken);
        }

        if (installed.Length == 0)
        {
            logger.LogWarning("No versions installed and no `.fgvm-version` file found.");
            throw new ArgumentException(Messages.NoInstallationsAndNoVersionFile);
        }

        if (!outputConsole.Profile.Capabilities.Interactive)
        {
            throw new ArgumentException(Messages.VersionQueryRequiredInNonInteractiveShell("fgvm local"));
        }

        // No `.fgvm-version` found, prompt for selection
        return await Set.ShowSetVersionPrompt(installed, outputConsole, cancellationToken);
    }

    private async Task<string> HandleProjectInfoAsync(Release projectRelease,
        string[] installed,
        bool forceInteractive,
        IAnsiConsole outputConsole,
        bool exact,
        CancellationToken cancellationToken
    )
    {
        var projectVersion = projectRelease.ReleaseNameWithRuntime;
        var versionQuery = exact ? projectVersion : projectRelease.Version;

        // If interactive mode is forced, show selection regardless of matching versions
        if (forceInteractive)
        {
            if (installed.Length <= 0)
            {
                throw new ArgumentException(Messages.NoVersionsInstalledPrompt);
            }

            if (!outputConsole.Profile.Capabilities.Interactive)
            {
                throw new ArgumentException(Messages.VersionQueryRequiredInNonInteractiveShell("fgvm local"));
            }

            outputConsole.MarkupLine(Messages.ProjectSpecifiesVersion(projectVersion, projectRelease.RuntimeDisplaySuffix));
            outputConsole.MarkupLine(Messages.ChooseFromInstalled);
            return await Set.ShowSetVersionPrompt(installed, outputConsole, cancellationToken);
        }

        var matchingVersion = TryFindInstalledProjectVersion(versionQuery, projectRelease.IsDotNet, installed, exact);

        if (matchingVersion is not null)
        {
            // Matching version already installed, create the file quietly
            return matchingVersion;
        }

        // Not installed, auto-install
        logger.LogInformation("Project version {ProjectVersion} is not installed, automatically installing it.", projectVersion);
        outputConsole.MarkupLine(Messages.ProjectVersionNotInstalled(projectVersion, projectRelease.RuntimeDisplaySuffix));

        // We already have projectRelease validated, no need to revalidate
        outputConsole.MarkupLine(Messages.InstallingProjectVersion(projectVersion, projectRelease.RuntimeDisplaySuffix));

        // A pin is one exact triplet; project.godot supplies separate fuzzy query terms
        string[] installQuery = exact ? [projectVersion] : projectVersion.Split('-');
        InstallationOutcome installOutcome;
        switch (await installationService.InstallByQueryAsync(installQuery, new Progress<OperationProgress<InstallationStage>>(),
                    cancellationToken: cancellationToken))
        {
            case Result<InstallationOutcome, InstallationError>.Success(var outcome):
                installOutcome = outcome;
                break;
            case Result<InstallationOutcome, InstallationError>.Failure(var error):
                outputConsole.MarkupLine(Messages.FailedToInstallProjectVersion(projectVersion, projectRelease.RuntimeDisplaySuffix));

                if (exact)
                {
                    throw CreateExactInstallationException(projectVersion, error);
                }

                if (installed.Length <= 0)
                {
                    throw new InvalidOperationException("No versions installed. Install a version first with: fgvm install <version>");
                }

                outputConsole.MarkupLine(Messages.ChooseFromInstalled);
                return await Set.ShowSetVersionPrompt(installed, outputConsole, cancellationToken);
            default:
                throw new InvalidOperationException("Unexpected Result type");
        }

        var releaseNameWithRuntime = installOutcome switch
        {
            InstallationOutcome.NewInstallation(var name, _, _) => name,
            InstallationOutcome.AlreadyInstalled(var name) => name,
            _ => throw new InvalidOperationException(Messages.UnknownInstallationOutcome)
        };

        outputConsole.MarkupLine(Messages.SuccessfullyInstalled(releaseNameWithRuntime));
        return releaseNameWithRuntime;
    }

    private Exception CreateExactInstallationException(string version, InstallationError error) => error switch
    {
        InstallationError.NotFound(var requestedVersion) =>
            new ArgumentException(Markup.Remove(Messages.InstallationNotFound(requestedVersion, hostSystem))),
        InstallationError.InvalidQuery(var message) => new ArgumentException(message),
        InstallationError.ChecksumMismatch(var expected, var actual, var fileName) =>
            new SecurityException(Markup.Remove(Messages.ChecksumMismatch(fileName, expected, actual))),
        InstallationError.Failed(var reason) => new InvalidOperationException(
            $"Unable to install pinned Godot version `{version}`: {reason}"),
        _ => new InvalidOperationException($"Unable to install pinned Godot version `{version}`.")
    };

    private async Task<string> HandleQueryModeAsync(string[] query,
        string[] installed,
        IAnsiConsole outputConsole,
        CancellationToken cancellationToken
    )
    {
        // Installed registry entries include runtime suffixes, while release queries resolve from runtime-neutral release names.
        var installedReleaseNames = GetInstalledReleaseNames(installed);
        switch (releaseManager.ResolveReleaseQuery(query, installedReleaseNames))
        {
            case Result<Release, QueryError>.Success(var release) when IsInstalled(release, installed):
                return release.ReleaseNameWithRuntime;
            case Result<Release, QueryError>.Success:
            case Result<Release, QueryError>.Failure(QueryError.NotFound):
                break;
            case Result<Release, QueryError>.Failure(var error):
                throw new ArgumentException(GetQueryErrorMessage(error, query));
            default:
                throw new InvalidOperationException("Unexpected Result type");
        }

        logger.LogInformation("Version matching '{Query}' not installed, attempting to install it.", string.Join(" ", query));
        outputConsole.MarkupLine(Messages.NoInstalledVersionMatching(string.Join(" ", query)));
        outputConsole.MarkupLine(Messages.Installing(string.Join(" ", query)));

        // Try to install
        InstallationOutcome installOutcome;
        switch (await installationService.InstallByQueryAsync(query, new Progress<OperationProgress<InstallationStage>>(),
                    cancellationToken: cancellationToken))
        {
            case Result<InstallationOutcome, InstallationError>.Success(var outcome):
                installOutcome = outcome;
                break;
            case Result<InstallationOutcome, InstallationError>.Failure(InstallationError.NotFound notFound):
                outputConsole.MarkupLine(Messages.FailedToInstallMatching(string.Join(" ", query)));
                throw new ArgumentException(Markup.Remove(Messages.InstallationNotFound(notFound.Version, hostSystem)));
            case Result<InstallationOutcome, InstallationError>.Failure(InstallationError.InvalidQuery invalidQuery):
                outputConsole.MarkupLine(Messages.FailedToInstallMatching(string.Join(" ", query)));
                throw new ArgumentException(invalidQuery.Message);
            case Result<InstallationOutcome, InstallationError>.Failure(var error):
                outputConsole.MarkupLine(Messages.FailedToInstallMatching(string.Join(" ", query)));

                if (query is [var candidate] && Release.TryParseExactName(candidate) is not null)
                {
                    throw CreateExactInstallationException(candidate, error);
                }

                if (installed.Length <= 0)
                {
                    throw new InvalidOperationException(Messages.InstallationFailedNoVersions);
                }

                outputConsole.MarkupLine(Messages.ChooseFromInstalled);
                return await Set.ShowSetVersionPrompt(installed, outputConsole, cancellationToken);
            default:
                throw new InvalidOperationException("Unexpected Result type");
        }

        // Re-check installed versions after installation.
        var updatedInstalled = ListInstallations().ToArray();
        var updatedReleaseNames = GetInstalledReleaseNames(updatedInstalled);
        var foundVersion = releaseManager.ResolveReleaseQuery(query, updatedReleaseNames) switch
        {
            Result<Release, QueryError>.Success(var release) when IsInstalled(release, updatedInstalled) =>
                release.ReleaseNameWithRuntime,
            Result<Release, QueryError>.Success => null,
            Result<Release, QueryError>.Failure(QueryError.NotFound) => null,
            Result<Release, QueryError>.Failure(var error) => throw new ArgumentException(GetQueryErrorMessage(error, query)),
            _ => throw new InvalidOperationException("Unexpected Result type")
        };

        if (foundVersion == null)
        {
            outputConsole.MarkupLine(Messages.InstallationSucceededButNotFound);
            throw new InvalidOperationException(Messages.InstallationSucceededButNotFound);
        }

        var releaseNameWithRuntime = installOutcome switch
        {
            InstallationOutcome.NewInstallation(var name, _, _) => name,
            InstallationOutcome.AlreadyInstalled(var name) => name,
            _ => throw new InvalidOperationException(Messages.UnknownInstallationOutcome)
        };

        outputConsole.MarkupLine(Messages.SuccessfullyInstalled(releaseNameWithRuntime));
        return foundVersion;
    }

    private static string[] GetInstalledReleaseNames(IEnumerable<string> installedVersions) =>
        installedVersions
            .Select(RemoveRuntimeSuffix)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static string RemoveRuntimeSuffix(string releaseNameWithRuntime) => releaseNameWithRuntime switch
    {
        _ when releaseNameWithRuntime.EndsWith("-mono", StringComparison.OrdinalIgnoreCase) => releaseNameWithRuntime[..^5],
        _ when releaseNameWithRuntime.EndsWith("-standard", StringComparison.OrdinalIgnoreCase) => releaseNameWithRuntime[..^9],
        _ => releaseNameWithRuntime
    };

    private static bool IsInstalled(Release release, IEnumerable<string> installedVersions) =>
        installedVersions.Contains(release.ReleaseNameWithRuntime, StringComparer.OrdinalIgnoreCase) ||
        release.RuntimeEnvironment == RuntimeEnvironment.Standard &&
        installedVersions.Contains(release.ReleaseName, StringComparer.OrdinalIgnoreCase);

    private static string GetQueryErrorMessage(QueryError error, string[] query) => error switch
    {
        QueryError.EmptyQuery => "Version query is required.",
        QueryError.InvalidQuery invalid => invalid.Message,
        QueryError.NotFound notFound => $"Unable to find Godot release with query `{notFound.Query}`.",
        _ => $"Unable to find Godot release with query `{string.Join(" ", query)}`."
    };

    /// <summary>
    ///     Creates a confirmation prompt for automatic installation.
    /// </summary>
    private async Task<bool> PromptForInstallationAsync(string projectVersion, bool isDotNet, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!console.Profile.Capabilities.Interactive)
        {
            return false;
        }

        try
        {
            var runtimeText = isDotNet ? " [[.NET]]" : "";

            var confirmPrompt =
                new ConfirmationPrompt(Messages.ProjectRequiresInstall(projectVersion, runtimeText))
                {
                    DefaultValue = true
                };

            return await confirmPrompt.ShowAsync(console, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // If prompting fails (e.g., non-interactive environment), default to false
            return false;
        }
    }
}
