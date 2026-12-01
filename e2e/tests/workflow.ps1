Set-StrictMode -Version Latest

Suite "workflow" {
    Test "invalid operations do not install anything" {
        $install = Run "install" "nonexistent-version-999"
        $local = Run "local" "nonexistent-version-999"
        $set = Run "set" "nonexistent-version-999"

        Assert.ExitCode 2 $install "fgvm install should reject an unknown version."
        Assert.ExitCode 2 $local "fgvm local should reject an unknown version."
        Assert.ExitCode 1 $set "fgvm set should reject an unknown version."

        $list = Run "list" "--json"

        Assert.ExitCode 0 $list "fgvm list --json"
        Assert.Empty (Json $list.Stdout) "Invalid operations should not install versions."
    }

    Test "install reports a missing valid version without markup" {
        $install = Run "install" "9.999"

        Assert.ExitCode 2 $install "fgvm install should reject a valid version that does not exist."
        Assert.Contains "Version 9.999 could not be found" $install.Stderr
        Assert.NotContains "[red]" $install.Stderr
    }

    Test "selects a seeded version with a partial query" {
        $stable = Add-FixtureInstallation "4.6.2-stable"
        $older = Add-FixtureInstallation "4.5-stable" -Default

        $set = Run "set" "4.6"
        $which = Run "which"

        Assert.ExitCode 0 $set "fgvm set 4.6"
        Assert.Contains "4.6.2-stable-standard" $set.Stdout
        Assert.ExitCode 0 $which "fgvm which"

        Assert.Equal ([System.IO.Path]::GetFullPath($stable.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
        Assert.NotEqual ([System.IO.Path]::GetFullPath($older.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
    }

    Test "install --default sets an already installed release as the default" {
        Add-FixtureInstallation "4.5-stable" -Default | Out-Null
        $selected = Add-FixtureInstallation "4.6.2-stable"

        $install = Run "install" "--default" $selected.Name

        Assert.ExitCode 0 $install "set an already installed release as the default"
        Assert.Contains "already installed" $install.Stdout
        Assert.Equal $selected.Key (Manifest.From $Context.InstallationsPath)["default"]
        $which = Run "which"
        Assert.ExitCode 0 $which "resolve the new default"
        Assert.Equal ([System.IO.Path]::GetFullPath($selected.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
    }

    Test "invalid triplets do not install available prereleases" {
        $install = Run "install" "4.7-dev-mono"
        $list = Run "list" "--json"

        Assert.ExitCode 2 $install "fgvm install 4.7-dev-mono"
        Assert.Contains "triplet" $install.Stderr
        Assert.ExitCode 0 $list "fgvm list --json"
        Assert.Empty (Json $list.Stdout)
    }

    Test "space-separated queries stay fuzzy while release names install exactly" {
        $missingStable = Run "install" "4.6-stable"
        $incompleteDev = Run "install" "4.7-dev"
        $stable = Run "install" "4.6" "stable"
        $dev = Run "install" "4.7" "dev"
        $mono = Run "install" "4.7-dev1-mono"
        $list = Run "list" "--json"

        Assert.ExitCode 2 $missingStable "fgvm install 4.6-stable"
        Assert.ExitCode 2 $incompleteDev "fgvm install 4.7-dev"
        Assert.ExitCode 0 $stable "fgvm install 4.6 stable"
        Assert.ExitCode 0 $dev "fgvm install 4.7 dev"
        Assert.ExitCode 0 $mono "fgvm install 4.7-dev1-mono"
        Assert.ExitCode 0 $list "fgvm list --json"
        $installed = Json $list.Stdout
        Assert.Equal 3 $installed.Count
        Assert.ContainsAll @($installed.name) "4.6.2-stable-standard" "4.7-dev1-standard" "4.7-dev1-mono"
    }

    Test "missing exact releases fail for install and project pins despite an installed patch" {
        Add-FixtureInstallation "4.6.2-stable" -Default | Out-Null
        $projectPath = Join-Path $Context.WorkPath "missing-pin"
        New-Item -ItemType Directory -Path $projectPath -Force | Out-Null
        $versionPath = Join-Path $projectPath ".fgvm-version"
        $pin = "4.6-stable-standard"
        Set-Content -LiteralPath $versionPath -Value $pin -NoNewline

        $install = Run "install" $pin
        $local = Run -Cwd $projectPath "local"

        Assert.ExitCode 2 $install "fgvm install with a missing exact release"
        Assert.ExitCode 2 $local "fgvm local with a missing exact pin"
        Assert.Contains "Version $pin could not be found" $install.Stderr
        Assert.Contains "Version $pin could not be found" $local.Stderr
        Assert.NotContains "[red]" $install.Stderr
        Assert.NotContains "[red]" $local.Stderr
        Assert.Equal $pin (File.Read $versionPath)
    }

    Test "selects a seeded mono runtime" {
        $standard = Add-FixtureInstallation "4.6.2-stable" -Default
        $mono = Add-FixtureInstallation "4.6.2-stable" "mono"

        $set = Run "set" "4.6" "mono"
        $which = Run "which"

        Assert.ExitCode 0 $set "fgvm set 4.6 mono"
        Assert.ExitCode 0 $which "fgvm which"
        Assert.Equal ([System.IO.Path]::GetFullPath($mono.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
        Assert.NotEqual ([System.IO.Path]::GetFullPath($standard.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
    }

    Test "which prefers a local version over the global default" {
        $stable = Add-FixtureInstallation "4.6.2-stable" -Default
        $older = Add-FixtureInstallation "4.5-stable"
        $projectPath = Join-Path $Context.WorkPath "local-which"
        New-Item -ItemType Directory -Path $projectPath -Force | Out-Null
        Set-Content -LiteralPath (Join-Path $projectPath ".fgvm-version") -Value $older.Name -NoNewline

        $which = Run -Cwd $projectPath "which"

        Assert.ExitCode 0 $which "fgvm which with local version"
        Assert.Equal ([System.IO.Path]::GetFullPath($older.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
        Assert.NotEqual ([System.IO.Path]::GetFullPath($stable.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
    }

    Test "keeps the current default when a set query does not match" {
        $stable = Add-FixtureInstallation "4.6.2-stable" -Default

        $set = Run "set" "9.999"
        $which = Run "which"

        Assert.ExitCode 1 $set "fgvm set 9.999"
        Assert.Equal ([System.IO.Path]::GetFullPath($stable.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
    }
}
