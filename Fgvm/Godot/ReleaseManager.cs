using Fgvm.Environment;
using Fgvm.Godot.Download;
using Fgvm.Types;

namespace Fgvm.Godot;

/// <summary>
///     Resolves, filters, and fetches Godot releases.
/// </summary>
public interface IReleaseManager
{
    /// <summary>
    ///     Lists available release identifiers.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Release identifiers, or a network error.</returns>
    /// <exception cref="OperationCanceledException">Thrown when release lookup is canceled.</exception>
    Task<Result<IEnumerable<string>, NetworkError>> ListReleases(CancellationToken cancellationToken);

    /// <summary>
    ///     Searches available remote releases using the supplied query.
    /// </summary>
    /// <param name="query">Version query arguments.</param>
    /// <param name="fetchMode">Whether to use the local cache or force a remote refresh.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Matching release identifiers, or a network error.</returns>
    /// <exception cref="OperationCanceledException">Thrown when release lookup is canceled.</exception>
    Task<Result<IEnumerable<string>, NetworkError>> SearchRemoteReleases(string[] query,
        ReleaseFetchMode fetchMode,
        CancellationToken cancellationToken
    );

    /// <summary>
    ///     Gets SHA512 checksum metadata for a release.
    /// </summary>
    /// <param name="release">The release whose checksum metadata should be fetched.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Checksum metadata, or a network error.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the request is canceled.</exception>
    Task<Result<string, NetworkError>> GetSha512(Release release, CancellationToken cancellationToken);

    /// <summary>
    ///     Downloads a release zip file directly to <paramref name="destinationPath" />.
    /// </summary>
    /// <param name="filename">The zip filename to fetch.</param>
    /// <param name="release">The release that owns the zip.</param>
    /// <param name="destinationPath">The file path to write the downloaded archive to.</param>
    /// <param name="progress">Optional progress sink.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The lowercase hex SHA-512 checksum of the downloaded file, or a network error.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the request is canceled.</exception>
    Task<Result<string, NetworkError>> DownloadZipFileAsync(string filename,
        Release release,
        string destinationPath,
        IProgress<DownloadProgress>? progress,
        CancellationToken cancellationToken
    );

    /// <summary>
    ///     Resolves a version query against available release identifiers.
    /// </summary>
    /// <param name="query">Version query arguments.</param>
    /// <param name="releaseIds">Available release identifiers.</param>
    /// <returns>The resolved release, or a query error.</returns>
    Result<Release, QueryError> ResolveReleaseQuery(string[] query, string[] releaseIds);

    /// <summary>
    ///     Resolves a version query without binding it to the current host platform.
    /// </summary>
    /// <param name="query">Version query arguments.</param>
    /// <param name="releaseIds">Available release identifiers.</param>
    /// <returns>The resolved release, or a query error.</returns>
    Result<Release, QueryError> ResolveReleaseQueryWithoutPlatform(string[] query, string[] releaseIds);

    /// <summary>
    ///     Filters release identifiers by version query.
    /// </summary>
    /// <param name="query">Version query arguments.</param>
    /// <param name="releaseNames">Release identifiers to filter.</param>
    /// <param name="chronological">Whether to sort by version-first display order instead of selection preference.</param>
    /// <returns>Matching release identifiers.</returns>
    IEnumerable<string> FilterReleasesByQuery(string[] query, string[] releaseNames, bool chronological = false);

    /// <summary>
    ///     Filters release identifiers without binding them to the current host platform.
    /// </summary>
    /// <param name="query">Version query arguments.</param>
    /// <param name="releaseNames">Release identifiers to filter.</param>
    /// <param name="chronological">Whether to sort by version-first display order instead of selection preference.</param>
    /// <returns>Matching release identifiers.</returns>
    IEnumerable<string> FilterReleasesByQueryWithoutPlatform(string[] query, string[] releaseNames, bool chronological = false);

    /// <summary>
    ///     Finds an installed release compatible with a project requirement.
    /// </summary>
    /// <param name="projectVersion">The project-required version.</param>
    /// <param name="isDotNet">Whether the project requires Mono/.NET.</param>
    /// <param name="installedReleaseIds">Installed release identifiers.</param>
    /// <returns>The compatible release identifier, or a compatibility error.</returns>
    Result<string, CompatibilityError> FindCompatibleVersionResult(string projectVersion,
        bool isDotNet,
        IEnumerable<string> installedReleaseIds
    );

    /// <summary>
    ///     Creates a release model for the current host platform.
    /// </summary>
    /// <param name="versionString">The release version string.</param>
    /// <returns>The release, or a parse/platform error.</returns>
    Result<Release, ReleaseParseError> CreateRelease(string versionString);

    /// <summary>
    ///     Creates a release model without host platform selection.
    /// </summary>
    /// <param name="versionString">The release version string.</param>
    /// <returns>The release, or a parse error.</returns>
    Result<Release, ReleaseParseError> CreateReleaseWithoutPlatform(string versionString);
}

public sealed class ReleaseManager(
    IHostSystem hostSystem,
    PlatformStringProvider platformStringProvider,
    IDownloadClient downloadClient,
    IReleaseCatalog releaseCatalog
) : IReleaseManager
{
    /// <inheritdoc />
    public async Task<Result<IEnumerable<string>, NetworkError>> ListReleases(CancellationToken cancellationToken)
    {
        var result = await releaseCatalog.ReadReleaseIds(ReleaseFetchMode.UseCache, cancellationToken);
        return result switch
        {
            Result<string[], NetworkError>.Success(var releases) =>
                new Result<IEnumerable<string>, NetworkError>.Success(releases),
            Result<string[], NetworkError>.Failure(NetworkError.ManifestRefreshFailure(var releaseIds)) =>
                new Result<IEnumerable<string>, NetworkError>.Failure(
                    new NetworkError.ManifestRefreshFailure(releaseIds)),
            Result<string[], NetworkError>.Failure(var error) =>
                new Result<IEnumerable<string>, NetworkError>.Failure(error),
            _ => throw new InvalidOperationException("Unexpected Result type")
        };
    }

    /// <inheritdoc />
    public async Task<Result<IEnumerable<string>, NetworkError>> SearchRemoteReleases(string[] query,
        ReleaseFetchMode fetchMode,
        CancellationToken cancellationToken
    )
    {
        IEnumerable<string> SearchNames(string[] releaseIds) =>
            FilterReleasesByQueryCore(query, releaseIds, true, TryCreateRelease, true);

        var result = await releaseCatalog.ReadReleaseIds(fetchMode, cancellationToken);
        return result switch
        {
            Result<string[], NetworkError>.Success(var releases) =>
                new Result<IEnumerable<string>, NetworkError>.Success(SearchNames(releases)),
            Result<string[], NetworkError>.Failure(NetworkError.ManifestRefreshFailure(var releaseIds)) =>
                new Result<IEnumerable<string>, NetworkError>.Failure(
                    new NetworkError.ManifestRefreshFailure(SearchNames(releaseIds.ToArray()).ToArray())),
            Result<string[], NetworkError>.Failure(var error) =>
                new Result<IEnumerable<string>, NetworkError>.Failure(error),
            _ => throw new InvalidOperationException("Unexpected Result type")
        };
    }

    /// <inheritdoc />
    public async Task<Result<string, NetworkError>> GetSha512(Release release, CancellationToken cancellationToken) =>
        await downloadClient.GetSha512(release, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<string, NetworkError>> DownloadZipFileAsync(string filename,
        Release release,
        string destinationPath,
        IProgress<DownloadProgress>? progress,
        CancellationToken cancellationToken
    ) =>
        await downloadClient.DownloadZipFileAsync(filename, release, destinationPath, progress, cancellationToken);

    /// <inheritdoc />
    public Result<Release, QueryError> ResolveReleaseQuery(string[] query, string[] releaseIds) =>
        FindReleaseByQuery(query, releaseIds, TryCreateRelease);

    /// <inheritdoc />
    public Result<Release, QueryError> ResolveReleaseQueryWithoutPlatform(string[] query, string[] releaseIds) =>
        FindReleaseByQuery(query, releaseIds, TryCreateReleaseWithoutPlatform);

    /// <inheritdoc />
    public IEnumerable<string> FilterReleasesByQuery(string[] query, string[] releaseNames, bool chronological = false)
        => FilterReleasesByQueryCore(query, releaseNames, chronological, TryCreateRelease);

    /// <inheritdoc />
    public IEnumerable<string> FilterReleasesByQueryWithoutPlatform(string[] query, string[] releaseNames, bool chronological = false)
        => FilterReleasesByQueryCore(query, releaseNames, chronological, TryCreateReleaseWithoutPlatform);

    /// <inheritdoc />
    public Result<Release, ReleaseParseError> CreateRelease(string versionString)
    {
        if (string.IsNullOrWhiteSpace(versionString))
        {
            return new Result<Release, ReleaseParseError>.Failure(new ReleaseParseError.EmptyVersion());
        }

        var release = Release.TryParse(versionString);
        if (release == null)
        {
            return new Result<Release, ReleaseParseError>.Failure(new ReleaseParseError.InvalidVersion(versionString));
        }

        var platformStringResult = platformStringProvider.GetPlatformString(release);

        return platformStringResult switch
        {
            Result<string, PlatformError>.Success(var platformString) =>
                new Result<Release, ReleaseParseError>.Success(release with
                {
                    OS = hostSystem.SystemInfo.CurrentOS,
                    PlatformString = platformString
                }),
            Result<string, PlatformError>.Failure(PlatformError.Unsupported(var unsupportedRelease, var os, var arch)) =>
                new Result<Release, ReleaseParseError>.Failure(new ReleaseParseError.UnsupportedPlatform(unsupportedRelease, os, arch)),
            _ => throw new InvalidOperationException("Unexpected Result type")
        };
    }

    /// <inheritdoc />
    public Result<Release, ReleaseParseError> CreateReleaseWithoutPlatform(string versionString)
    {
        if (string.IsNullOrWhiteSpace(versionString))
        {
            return new Result<Release, ReleaseParseError>.Failure(new ReleaseParseError.EmptyVersion());
        }

        var release = Release.TryParse(versionString);
        return release is null
            ? new Result<Release, ReleaseParseError>.Failure(new ReleaseParseError.InvalidVersion(versionString))
            : new Result<Release, ReleaseParseError>.Success(release);
    }

    /// <inheritdoc />
    public Result<string, CompatibilityError> FindCompatibleVersionResult(string projectVersion,
        bool isDotNet,
        IEnumerable<string> installedReleaseIds
    )
    {
        var versions = installedReleaseIds.ToList();

        if (versions.Count == 0)
        {
            return new Result<string, CompatibilityError>.Failure(new CompatibilityError.NoInstalledVersions());
        }

        var preferredRuntime = isDotNet ? RuntimeEnvironment.Mono : RuntimeEnvironment.Standard;

        // First, try exact match
        var exactMatch = versions.FirstOrDefault(v => v == projectVersion);
        if (exactMatch != null)
        {
            return new Result<string, CompatibilityError>.Success(exactMatch);
        }

        var minimumVersion = Version.TryParse(projectVersion, out var parsedVersion) ? parsedVersion : null;

        // Parse all compatible releases and find the best match
        var compatibleReleases = versions
            .Select(TryCreateRelease)
            .Where(release => release != null)
            .Cast<Release>()
            .Where(release =>
            {
                // Check if this release matches our criteria
                var versionString = $"{release.Major}.{release.Minor}";
                bool isVersionMatch;

                // If project.godot specifies "4.3.1", use an installed "4.3.1" or a newer patch such as "4.3.2"
                // Do not use an older patch ("4.3") or a different major/minor version ("4.4" or "5.0")
                if (minimumVersion is { Build: >= 0 and var minimumPatch, Revision: -1 })
                {
                    isVersionMatch = release.Major == minimumVersion.Major &&
                                     release.Minor == minimumVersion.Minor &&
                                     (release.Patch ?? 0) >= minimumPatch;
                }
                else if (projectVersion.Contains('.'))
                {
                    // Project version is like "4.3" - match exact major.minor
                    isVersionMatch = versionString == projectVersion;
                }
                else
                {
                    // Project version is like "4" - match major only
                    isVersionMatch = release.Major.ToString() == projectVersion;
                }

                return isVersionMatch && release.RuntimeEnvironment == preferredRuntime;
            })
            .ToArray();

        if (compatibleReleases.Length == 0)
        {
            return new Result<string, CompatibilityError>.Failure(new CompatibilityError.NotFound(projectVersion, isDotNet));
        }

        // Compatibility keeps project resolution stability-first instead of treating prereleases as upgrades.
        var bestRelease = OrderBySelectionPreference(compatibleReleases, release => release)
            .First();

        return new Result<string, CompatibilityError>.Success(bestRelease.ReleaseNameWithRuntime);
    }

    private IEnumerable<string> FilterReleasesByQueryCore(string[] query,
        string[] releaseNames,
        bool chronological,
        Func<string, Release?> createRelease,
        bool qualifyMonoNames = false
    )
    {
        return QueryMatches(query, releaseNames, createRelease,
                chronological ? QueryMode.ChronologicalSearch : QueryMode.Search) switch
            {
                Result<IEnumerable<(string OriginalName, Release Release)>, QueryError>.Success(var matches) =>
                    matches.Select(match => qualifyMonoNames && match.Release.IsDotNet
                        ? match.Release.ReleaseNameWithRuntime
                        : match.OriginalName),
                Result<IEnumerable<(string OriginalName, Release Release)>, QueryError>.Failure(QueryError.InvalidQuery(var message)) =>
                    throw new ArgumentException(message),
                _ => throw new InvalidOperationException("Unexpected query result")
            };
    }

    private static Result<IEnumerable<(string OriginalName, Release Release)>, QueryError> QueryMatches(string[] query,
        string[] releaseNames,
        Func<string, Release?> createRelease,
        QueryMode mode
    ) => ParseQuery(query) switch
    {
        Result<ParsedReleaseQuery, QueryError>.Success(var parsed) =>
            new Result<IEnumerable<(string OriginalName, Release Release)>, QueryError>.Success(
                MatchParsedQuery(parsed, releaseNames, createRelease, mode)),
        Result<ParsedReleaseQuery, QueryError>.Failure(var error) =>
            new Result<IEnumerable<(string OriginalName, Release Release)>, QueryError>.Failure(error),
        _ => throw new InvalidOperationException("Unexpected query result")
    };

    private static IEnumerable<(string OriginalName, Release Release)> MatchParsedQuery(ParsedReleaseQuery parsedQuery,
        string[] releaseNames,
        Func<string, Release?> createRelease,
        QueryMode mode
    )
    {
        if (parsedQuery.ExactRelease is { } exactRelease)
        {
            if (createRelease(exactRelease.ReleaseNameWithRuntime) is not { } release)
            {
                return [];
            }

            return releaseNames.Where(name =>
                    name.Equals(exactRelease.ReleaseName, StringComparison.OrdinalIgnoreCase) ||
                    name.Equals(exactRelease.ReleaseNameWithRuntime, StringComparison.OrdinalIgnoreCase))
                .Select(name => (name, release));
        }

        if (parsedQuery.Latest)
        {
            return MatchFuzzyQuery(parsedQuery, releaseNames, createRelease, QueryMode.Selection).Take(1);
        }

        return MatchFuzzyQuery(parsedQuery, releaseNames, createRelease, mode);
    }

    private static IEnumerable<(string OriginalName, Release Release)> MatchFuzzyQuery(ParsedReleaseQuery parsedQuery,
        string[] releaseNames,
        Func<string, Release?> createRelease,
        QueryMode mode
    )
    {
        if (mode == QueryMode.Selection && parsedQuery.Type.Length == 0 && int.TryParse(parsedQuery.Version, out _))
        {
            parsedQuery = parsedQuery with { Type = "stable" };
        }

        var runtime = parsedQuery.RuntimeFilter.Length == 0 && mode == QueryMode.Selection
            ? "standard"
            : parsedQuery.RuntimeFilter;
        var candidateNames = releaseNames.Where(name => name.StartsWith(parsedQuery.Version, StringComparison.OrdinalIgnoreCase));
        var matches = ResolveReleases(candidateNames, createRelease, runtime)
            .Where(match => MatchesReleaseQuery(match.Release, parsedQuery));

        return mode == QueryMode.ChronologicalSearch || mode == QueryMode.Selection && parsedQuery.Type.Length > 0
            ? matches.OrderByDescending(match => match.Release)
            : OrderBySelectionPreference(matches, match => match.Release);
    }

    private static IEnumerable<(string OriginalName, Release Release)> ResolveReleases(IEnumerable<string> releaseNames,
        Func<string, Release?> createRelease,
        string runtime
    )
    {
        var requestedRuntime = runtime == "mono" ? RuntimeEnvironment.Mono : RuntimeEnvironment.Standard;
        foreach (var name in releaseNames)
        {
            var hasRuntime = name.EndsWith("-standard", StringComparison.OrdinalIgnoreCase) ||
                             name.EndsWith("-mono", StringComparison.OrdinalIgnoreCase);
            var candidate = hasRuntime || requestedRuntime == RuntimeEnvironment.Standard ? name : $"{name}-mono";
            if (createRelease(candidate) is { } release &&
                (runtime.Length == 0 || release.RuntimeEnvironment == requestedRuntime))
            {
                yield return (name, release);
            }
        }
    }

    internal Release? TryFindReleaseByQuery(string[] query, string[] releaseNames)
    {
        var result = ResolveReleaseQuery(query, releaseNames);
        return result switch
        {
            Result<Release, QueryError>.Success(var release) => release,
            Result<Release, QueryError>.Failure => null,
            _ => throw new InvalidOperationException("Unexpected Result type")
        };
    }

    internal Release? TryFindReleaseByQueryWithoutPlatform(string[] query, string[] releaseNames)
    {
        var result = ResolveReleaseQueryWithoutPlatform(query, releaseNames);
        return result switch
        {
            Result<Release, QueryError>.Success(var release) => release,
            Result<Release, QueryError>.Failure => null,
            _ => throw new InvalidOperationException("Unexpected Result type")
        };
    }

    internal Release? TryCreateRelease(string versionString)
    {
        var result = CreateRelease(versionString);
        return result is Result<Release, ReleaseParseError>.Success(var release) ? release : null;
    }

    private Release? TryCreateReleaseWithoutPlatform(string versionString)
    {
        var result = CreateReleaseWithoutPlatform(versionString);
        return result is Result<Release, ReleaseParseError>.Success(var release) ? release : null;
    }

    internal string? FindCompatibleVersion(string projectVersion, bool isDotNet, IEnumerable<string> installedVersions)
    {
        var result = FindCompatibleVersionResult(projectVersion, isDotNet, installedVersions);
        return result switch
        {
            Result<string, CompatibilityError>.Success(var version) => version,
            Result<string, CompatibilityError>.Failure => null,
            _ => throw new InvalidOperationException("Unexpected Result type")
        };
    }

    private static Result<Release, QueryError> FindReleaseByQuery(string[] query,
        string[] releaseNames,
        Func<string, Release?> createRelease
    )
    {
        if (query is [])
        {
            return new Result<Release, QueryError>.Failure(new QueryError.EmptyQuery());
        }

        return QueryMatches(query, releaseNames, createRelease, QueryMode.Selection) switch
        {
            Result<IEnumerable<(string OriginalName, Release Release)>, QueryError>.Success(var matches)
                when matches.FirstOrDefault() is { Release: { } release } => release,
            Result<IEnumerable<(string OriginalName, Release Release)>, QueryError>.Success =>
                new Result<Release, QueryError>.Failure(new QueryError.NotFound(string.Join(' ', query))),
            Result<IEnumerable<(string OriginalName, Release Release)>, QueryError>.Failure(var error) =>
                new Result<Release, QueryError>.Failure(error),
            _ => throw new InvalidOperationException("Unexpected query result")
        };
    }

    internal static bool AllowsInstalledFallback(string[] query) =>
        ParseQuery(query) is Result<ParsedReleaseQuery, QueryError>.Success(
            { ExactRelease: null, Latest: false, Type: "", RuntimeFilter: "" });

    private static Result<ParsedReleaseQuery, QueryError> ParseQuery(string[] query)
    {
        if (query.Any(static token => token.Contains('-')))
        {
            if (query is [var name] && Release.TryParseExactName(name) is { } exact)
            {
                return new ParsedReleaseQuery("", "", "", ExactRelease: exact);
            }

            return new Result<ParsedReleaseQuery, QueryError>.Failure(new QueryError.InvalidQuery(
                $"Invalid release name `{string.Join(' ', query)}`. Use a complete release name such as `4.5-stable` or a full triplet such as `4.5-stable-standard`; use spaces for fuzzy queries."));
        }

        var tokens = Array.ConvertAll(query, static token => token.ToLowerInvariant());
        if (ArgumentValidator.GetInvalidArguments(tokens) is { Count: > 0 } invalid)
        {
            return new Result<ParsedReleaseQuery, QueryError>.Failure(new QueryError.InvalidQuery(
                $"Invalid arguments: {string.Join(", ", invalid)}. Valid arguments are version numbers (e.g. `4`, `4.2`), release types ({string.Join(", ", ReleaseType.Prefixes.Select(prefix => $"`{prefix}`"))}), and runtime environments (`mono`, `standard`)."));
        }

        var latest = false;
        string? version = null;
        var type = "";
        var runtime = "";

        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            switch (token)
            {
                case "latest":
                    latest = true;
                    break;
                case "mono" or "standard":
                    if (runtime is not "" && runtime != token)
                    {
                        return Conflicting("runtimes", runtime, token);
                    }

                    runtime = token;
                    break;
                case var _ when ReleaseType.Prefixes.FirstOrDefault(candidate => token.StartsWith(candidate, StringComparison.Ordinal)) is
                                    { } prefix:
                    // After a version, a number can complete a prerelease type: `4.8 beta 1` means `4.8 beta1`.
                    if (token == prefix && prefix is not "stable" && version is [var first, ..] && char.IsDigit(first) &&
                        tokens.AsSpan(i + 1) is [var number, ..] && number.All(char.IsAsciiDigit))
                    {
                        token += number;
                        i++;
                    }

                    if (type is not "" && type != token)
                    {
                        return Conflicting("release types", type, token);
                    }

                    type = token;
                    break;
                default:
                    if (version is not null && version != token)
                    {
                        return Conflicting("versions", version, token);
                    }

                    version = token;
                    break;
            }
        }

        if (latest)
        {
            var expectedTokenCount = 1 + (type is "" ? 0 : 1) + (runtime is "" ? 0 : 1);
            if (tokens.Length != expectedTokenCount)
            {
                return new Result<ParsedReleaseQuery, QueryError>.Failure(new QueryError.InvalidQuery(
                    "`latest` accepts one release type and one runtime at most."));
            }

            type = type is "" ? "stable" : type;
        }

        return new ParsedReleaseQuery(version ?? "", type, runtime, latest);

        static Result<ParsedReleaseQuery, QueryError> Conflicting(string scope, string first, string second) =>
            new Result<ParsedReleaseQuery, QueryError>.Failure(new QueryError.InvalidQuery(
                $"Conflicting {scope} in query: `{first}` and `{second}`. Specify one."));
    }

    private static bool MatchesReleaseQuery(Release release, ParsedReleaseQuery query)
    {
        var versionMatches = query.Version.Length == 0 ||
                             release.Version.StartsWith(query.Version, StringComparison.OrdinalIgnoreCase) &&
                             (release.Version.Length == query.Version.Length ||
                              release.Version[query.Version.Length] == '.');
        if (!versionMatches)
        {
            return false;
        }

        return query.Type.Length == 0 || release.Type is { } type &&
            (query.Type.Equals(type.Value, StringComparison.OrdinalIgnoreCase) ||
             query.Type.Equals(type.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    private static IOrderedEnumerable<T> OrderBySelectionPreference<T>(IEnumerable<T> source, Func<T, Release> releaseSelector) =>
        source
            .OrderByDescending(item => releaseSelector(item).Major)
            .ThenByDescending(item => releaseSelector(item).Type)
            .ThenByDescending(item => releaseSelector(item).Minor)
            .ThenByDescending(item => releaseSelector(item).Patch)
            .ThenByDescending(item => releaseSelector(item).RuntimeEnvironment)
            .ThenByDescending(item => releaseSelector(item).ReleaseNameWithRuntime, StringComparer.Ordinal);

    private enum QueryMode
    {
        Search,
        ChronologicalSearch,
        Selection
    }

    private readonly record struct ParsedReleaseQuery(
        string Version,
        string Type,
        string RuntimeFilter,
        bool Latest = false,
        Release? ExactRelease = null
    );
}
