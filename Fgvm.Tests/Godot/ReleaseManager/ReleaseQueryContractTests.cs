using Fgvm.Godot;
using Fgvm.Types;

namespace Fgvm.Tests.Godot.ReleaseManager;

public class ReleaseQueryContractTests
{
    [Theory]
    [InlineData("stable")]
    [InlineData("rc1")]
    [InlineData("beta2")]
    [InlineData("alpha3")]
    [InlineData("dev4")]
    public async Task ReleaseNameSelectsOnlyTheBaseStandardRelease(string type)
    {
        string[] releases = [$"4.1.2-{type}", $"4.1-{type}"];
        string[] installed = [$"4.1.2-{type}-standard", $"4.1-{type}-mono", $"4.1-{type}-standard"];
        var manager = new ReleaseManagerBuilder().WithReleases(releases).Build();
        var name = $"4.1-{type}";

        Assert.Equal($"{name}-standard",
            Assert.IsType<Result<Release, QueryError>.Success>(manager.ResolveReleaseQuery([name], releases))
                .Value.ReleaseNameWithRuntime);
        Assert.Equal([$"{name}-standard"], manager.FilterReleasesByQuery([name], installed));
        Assert.Equal([name], Assert.IsType<Result<IEnumerable<string>, NetworkError>.Success>(
            await manager.SearchRemoteReleases([name], ReleaseFetchMode.UseCache, CancellationToken.None)).Value);
    }

    [Theory]
    [InlineData("rc")]
    [InlineData("beta")]
    [InlineData("alpha")]
    [InlineData("dev")]
    public void BareReleaseTypeIsFuzzyButIncompleteNameIsInvalid(string type)
    {
        string[] releases = [$"4.1.2-{type}1", $"4.1-{type}10", $"4.1-{type}1"];
        var manager = new ReleaseManagerBuilder().Build();

        Assert.Equal($"4.1.2-{type}1-standard",
            Assert.IsType<Result<Release, QueryError>.Success>(manager.ResolveReleaseQuery(["4.1", type], releases))
                .Value.ReleaseNameWithRuntime);
        Assert.Equal($"4.1.2-{type}1-standard",
            Assert.IsType<Result<Release, QueryError>.Success>(manager.ResolveReleaseQuery(["4.1", $"{type}1"], releases))
                .Value.ReleaseNameWithRuntime);
        Assert.IsType<QueryError.InvalidQuery>(Assert.IsType<Result<Release, QueryError>.Failure>(
            manager.ResolveReleaseQuery([$"4.1-{type}"], releases)).Error);
    }

    [Theory]
    [InlineData("4.1-rc")]
    [InlineData("4.1-rc-standard")]
    [InlineData("4.1-mono")]
    [InlineData("4.1-stabl")]
    [InlineData("4.1-rc1", "mono")]
    public void InvalidOrMixedNamesCannotFallBackToFuzzyMatching(params string[] query)
    {
        string[] releases = ["4.1-rc1", "4.1.2-rc1", "4.1-stable"];
        var manager = new ReleaseManagerBuilder().Build();

        Assert.IsType<QueryError.InvalidQuery>(Assert.IsType<Result<Release, QueryError>.Failure>(
            manager.ResolveReleaseQuery(query, releases)).Error);
        Assert.Throws<ArgumentException>(() => manager.FilterReleasesByQuery(query, releases).ToArray());
    }

    [Theory]
    [InlineData("4.1", "4.2")]
    [InlineData("4.1", "mono", "standard")]
    [InlineData("standard", "4.1", "MONO")]
    [InlineData("4.1", "stable", "rc")]
    [InlineData("rc2", "4.1", "RC1")]
    public void ConflictingQueryTermsAreRejected(params string[] query)
    {
        string[] releases = ["4.1-rc1", "4.1-rc2", "4.1-stable", "4.2-stable"];
        var manager = new ReleaseManagerBuilder().Build();

        var failure = Assert.IsType<Result<Release, QueryError>.Failure>(manager.ResolveReleaseQuery(query, releases));
        Assert.IsType<QueryError.InvalidQuery>(failure.Error);
        Assert.Throws<ArgumentException>(() => manager.FilterReleasesByQuery(query, releases).ToArray());
    }

    [Fact]
    public void ExactNamesAndFuzzyQueriesAlsoResolveAgainstInstalledTriplets()
    {
        string[] installed = ["4.1-rc1-standard", "4.1-rc1-mono", "4.1.2-rc1-standard"];
        var manager = new ReleaseManagerBuilder().Build();

        Assert.Equal("4.1-rc1-standard", Assert.IsType<Result<Release, QueryError>.Success>(
            manager.ResolveReleaseQuery(["4.1-rc1"], installed)).Value.ReleaseNameWithRuntime);
        Assert.Equal("4.1-rc1-mono", Assert.IsType<Result<Release, QueryError>.Success>(
            manager.ResolveReleaseQuery(["4.1-rc1-mono"], installed)).Value.ReleaseNameWithRuntime);
        Assert.Equal("4.1.2-rc1-standard", Assert.IsType<Result<Release, QueryError>.Success>(
            manager.ResolveReleaseQuery(["4.1", "rc1"], installed)).Value.ReleaseNameWithRuntime);
        Assert.Equal(["4.1-rc1-mono"], manager.FilterReleasesByQuery(["4.1", "rc1", "mono"], installed));
    }
}
