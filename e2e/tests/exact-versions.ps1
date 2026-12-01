Set-StrictMode -Version Latest

function Use-ComparisonFixtures {
    $Context.FixtureManifestPath = Join-Path (Split-Path -Parent $Context.FixtureManifestPath) "comparison-manifest.json"
}

Suite "exact versions" {
    foreach ($runtime in @("standard", "mono")) {
        Test "exact $runtime stable release stays pinned while fuzzy queries select a newer patch" {
            Use-ComparisonFixtures
            $fuzzy = Run "install" "4.5" $runtime

            Assert.ExitCode 0 $fuzzy "fuzzy install with competing patches"
            $fuzzyList = Run "list" "--json"
            Assert.ExitCode 0 $fuzzyList "list after fuzzy install"
            Assert.Equal @("4.5.1-stable-$runtime") @((Json $fuzzyList.Stdout).name)
            $exact = Run "install" "4.5-stable-$runtime"

            Assert.ExitCode 0 $exact "exact install with competing patches"
            $list = Run "list" "--json"
            Assert.ExitCode 0 $list "fgvm list --json"
            $installed = Json $list.Stdout
            Assert.Equal 2 $installed.Count
            Assert.ContainsAll @($installed.name) "4.5-stable-$runtime" "4.5.1-stable-$runtime"

            $projectPath = Join-Path $Context.WorkPath "fuzzy-local"
            New-Item -ItemType Directory -Path $projectPath -Force | Out-Null
            $local = Run -Cwd $projectPath -Arguments @("local", "4.5", "stable", $runtime)

            Assert.ExitCode 0 $local "fuzzy local resolves before writing the pin"
            Assert.Equal "4.5.1-stable-$runtime" (File.Read (Join-Path $projectPath ".fgvm-version")).Trim()
        }

        foreach ($release in @(
            @{ Version = "4.7"; Type = "dev"; Exact = "dev1"; Latest = "dev10" },
            @{ Version = "4.6.2"; Type = "rc"; Exact = "rc2"; Latest = "rc20" }
        )) {
            Test "exact $runtime $($release.Exact) does not expand to $($release.Latest)" {
                Use-ComparisonFixtures
                $exactName = "$($release.Version)-$($release.Exact)-$runtime"
                $latestName = "$($release.Version)-$($release.Latest)-$runtime"
                $fuzzy = Run "install" $release.Version $release.Type $runtime

                Assert.ExitCode 0 $fuzzy "fuzzy prerelease install"
                $fuzzyList = Run "list" "--json"
                Assert.ExitCode 0 $fuzzyList "list after fuzzy prerelease install"
                Assert.Equal @($latestName) @((Json $fuzzyList.Stdout).name)
                $exact = Run "install" $exactName

                Assert.ExitCode 0 $exact "exact prerelease install"
                $list = Run "list" "--json"
                Assert.ExitCode 0 $list "fgvm list --json"
                $installed = Json $list.Stdout
                Assert.Equal 2 $installed.Count
                Assert.ContainsAll @($installed.name) $exactName $latestName
            }
        }

        Test "missing $runtime pin installs and launches only that release despite a newer default" {
            Use-ComparisonFixtures
            $newer = Add-FixtureInstallation "4.5.1-stable" $runtime -Default
            $projectPath = Join-Path $Context.WorkPath "pinned-project"
            New-Item -ItemType Directory -Path $projectPath -Force | Out-Null
            $versionPath = Join-Path $projectPath ".fgvm-version"
            $pin = "4.5-stable-$runtime"
            Set-Content -LiteralPath $versionPath -Value $pin -NoNewline

            foreach ($arguments in @(@("which"), @("godot", "--attached", "--args", "--fgvm-mock-print-directory"))) {
                $missing = Run -Cwd $projectPath -Arguments $arguments

                Assert.ExitCode 1 $missing "missing pin must not use the newer installed patch"
                Assert.Equal "" $missing.Stdout.Trim()
                Assert.Equal $pin (File.Read $versionPath)
                Assert.False (File.Exists $newer.MockInvocationPath)
            }

            $local = Run -Cwd $projectPath "local"

            Assert.ExitCode 0 $local "install the existing pin"
            Assert.Equal $pin (File.Read $versionPath).Trim()
            $firstPin = File.Read $versionPath
            $which = Run -Cwd $projectPath "which"
            $godot = Run -Cwd $projectPath "godot" "--attached" "--args" "--fgvm-mock-print-directory"
            $repeat = Run -Cwd $projectPath "local"

            Assert.ExitCode 0 $which "resolve the exact pin"
            Assert.Contains $pin $which.Stdout
            Assert.NotContains $newer.Name $which.Stdout
            Assert.ExitCode 0 $godot "launch the exact pin"
            Assert.Contains $pin (($godot.Stdout -replace "\s+", " ").Trim())
            Assert.NotContains $newer.Name $godot.Stdout
            Assert.False (File.Exists $newer.MockInvocationPath)
            Assert.ExitCode 0 $repeat "repeat local with both releases installed"
            Assert.Equal $firstPin (File.Read $versionPath)

            $list = Run "list" "--json"
            Assert.ExitCode 0 $list "fgvm list --json"
            $installed = Json $list.Stdout
            Assert.Equal 2 $installed.Count
            Assert.ContainsAll @($installed.name) $pin $newer.Name
            Assert.Equal $newer.Key (Manifest.From $Context.InstallationsPath)["default"]
        }

        Test "$runtime pins accept casing and whitespace without rewriting on read" {
            Use-ComparisonFixtures
            $newer = Add-FixtureInstallation "4.5.1-stable" $runtime -Default
            $exact = Add-FixtureInstallation "4.5-stable" $runtime
            $projectPath = Join-Path $Context.WorkPath "formatted-pin"
            New-Item -ItemType Directory -Path $projectPath -Force | Out-Null
            $versionPath = Join-Path $projectPath ".fgvm-version"
            $pin = "`t$($exact.Name.ToUpperInvariant())`r`n"
            Set-Content -LiteralPath $versionPath -Value $pin -NoNewline

            $which = Run -Cwd $projectPath "which"
            $godot = Run -Cwd $projectPath "godot" "--attached" "--args" "--fgvm-mock-print-directory"

            Assert.ExitCode 0 $which "case-insensitive pin lookup"
            Assert.Equal ([System.IO.Path]::GetFullPath($exact.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
            Assert.ExitCode 0 $godot "launch a whitespace-padded pin"
            Assert.True (File.Exists $exact.MockInvocationPath)
            Assert.False (File.Exists $newer.MockInvocationPath)
            Assert.Equal $pin (File.Read $versionPath)
        }

        foreach ($failure in @("checksum", "missing-download")) {
            Test "failed $runtime exact $failure installation preserves the pin and installed alternatives" {
                Use-ComparisonFixtures
                $newer = Add-FixtureInstallation "4.5.1-stable" $runtime -Default
                $projectPath = Join-Path $Context.WorkPath "failed-pin"
                New-Item -ItemType Directory -Path $projectPath -Force | Out-Null
                $versionPath = Join-Path $projectPath ".fgvm-version"
                $pin = "4.5-stable-$runtime"
                Set-Content -LiteralPath $versionPath -Value $pin -NoNewline

                $fixtureRoot = Split-Path -Parent $Context.FixtureManifestPath
                $manifest = Manifest.From $Context.FixtureManifestPath
                $failedZip = Join-Path $Context.WorkPath "failed-download.zip"
                if ($failure -eq "checksum") {
                    Set-Content -LiteralPath $failedZip -Value "corrupted download" -NoNewline
                }
                foreach ($artifact in $manifest["artifacts"]) {
                    $artifact["zipPath"] = [System.IO.Path]::GetFullPath($artifact["zipPath"], $fixtureRoot)
                    if ($artifact["releaseName"] -eq "4.5-stable" -and $artifact["runtime"] -eq $runtime) {
                        $artifact["zipPath"] = $failedZip
                    }
                }
                $failedManifest = Join-Path $Context.WorkPath "failed-manifest.json"
                Manifest.Write $failedManifest $manifest
                $environment = @{ FGVM_INTEGRATION_FIXTURE_MANIFEST = $failedManifest }

                foreach ($arguments in @(@("install", $pin), @("local", $pin), @("local"))) {
                    $logOffset = if (File.Exists $Context.LogPath) { (File.Read $Context.LogPath).Length } else { 0 }
                    $result = Run -Cwd $projectPath -Environment $environment -Arguments $arguments
                    $output = (($result.Stdout + $result.Stderr) -replace "\s+", " ").Trim()
                    $diagnostics = $output + (File.Read $Context.LogPath).Substring($logOffset)

                    Assert.ExitCode 1 $result "failed exact installation"
                    Assert.Contains $(if ($failure -eq "checksum") { "Checksum mismatch" } else { "Failed to copy fixture zip" }) $diagnostics
                    Assert.NotContains "Choose from installed" $output
                    Assert.NotContains "cannot prompt" $output
                    Assert.Equal $pin (File.Read $versionPath)
                    Assert.False (File.Exists $newer.MockInvocationPath)
                    $list = Run "list" "--json"
                    Assert.ExitCode 0 $list "list after failed installation"
                    Assert.Equal @($newer.Name) @((Json $list.Stdout).name)
                    Assert.Equal $newer.Key (Manifest.From $Context.InstallationsPath)["default"]
                }
            }
        }

        Test "$runtime project patch requirements remain lower bounds rather than exact pins" {
            Use-ComparisonFixtures
            $newer = Add-FixtureInstallation "4.5.1-stable" $runtime
            $projectPath = Join-Path $Context.WorkPath "project-patch"
            New-Item -ItemType Directory -Path $projectPath -Force | Out-Null
            $projectFile = Join-Path $projectPath "project.godot"
            $versionPath = Join-Path $projectPath ".fgvm-version"
            $runtimeSection = if ($runtime -eq "mono") { "`n[dotnet]`nproject/assembly_name=`"Fixture`"" } else { "" }
            Set-Content -LiteralPath $projectFile -Value "config/features=PackedStringArray(`"4.5.2`")$runtimeSection" -NoNewline

            $tooOld = Run -Cwd $projectPath "local"

            Assert.ExitCode 1 $tooOld "older installed patch must not satisfy the project requirement"
            Assert.False (File.Exists $versionPath)

            Set-Content -LiteralPath $projectFile -Value "config/features=PackedStringArray(`"4.5.0`")$runtimeSection" -NoNewline
            $compatible = Run -Cwd $projectPath "local"

            Assert.ExitCode 0 $compatible "newer compatible patch satisfies the project requirement"
            Assert.Equal $newer.Name (File.Read $versionPath).Trim()
        }
    }

    Test "a release name selects the same installation across commands" {
        Use-ComparisonFixtures
        $base = Add-FixtureInstallation "4.5-stable"
        $patch = Add-FixtureInstallation "4.5.1-stable" -Default
        $mono = Add-FixtureInstallation "4.5-stable" "mono"
        $templatesRoot = Join-Path $Context.RootPath "godot-export-templates"
        $environment = @{ FGVM_GODOT_EXPORT_TEMPLATES_DIR = $templatesRoot }
        $baseTemplate = Join-Path $templatesRoot "4.5.stable"
        $monoTemplate = Join-Path $templatesRoot "4.5.stable.mono"
        $seedTemplate = Run -Environment $environment -Arguments @("template", "install", $mono.Name)
        Assert.ExitCode 0 $seedTemplate "seed competing Mono templates"

        $search = Run "search" "--json" "4.5-stable"
        $set = Run "set" "4.5-stable"
        $default = Run "which"
        $which = Run "which" "4.5-stable"
        $godot = Run "godot" "--attached" "--query" "4.5-stable" "--args" "--fgvm-mock-print-directory"
        $projectPath = Join-Path $Context.WorkPath "exact-name-project"
        New-Item -ItemType Directory -Path $projectPath -Force | Out-Null
        $local = Run -Cwd $projectPath "local" "4.5-stable"
        $templateInstall = Run -Environment $environment -Arguments @("template", "install", "4.5-stable")
        Assert.ExitCode 0 $templateInstall "template install exact release name"
        Assert.Equal "mock export template for 4.5-stable standard" (File.Read (Join-Path $baseTemplate "mock-template.txt"))
        $templateRemove = Run -Environment $environment -Arguments @("template", "remove", "4.5-stable")
        $remove = Run "remove" "4.5-stable"
        $list = Run "list" "--json"

        Assert.ExitCode 0 $search "search exact release name"
        Assert.Equal @("4.5-stable") @((Json $search.Stdout) | ForEach-Object { $_.name })
        Assert.ExitCode 0 $set "set exact release name"
        Assert.ExitCode 0 $default "which after setting the default"
        Assert.Equal ([System.IO.Path]::GetFullPath($base.ExecutablePath)) ([System.IO.Path]::GetFullPath($default.Stdout.Trim()))
        Assert.ExitCode 0 $which "which exact release name"
        Assert.Equal ([System.IO.Path]::GetFullPath($base.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
        Assert.ExitCode 0 $godot "launch exact release name"
        Assert.Contains $base.Name $godot.Stdout
        Assert.NotContains $patch.Name $godot.Stdout
        Assert.ExitCode 0 $local "local exact release name"
        Assert.Equal $base.Name (File.Read (Join-Path $projectPath ".fgvm-version")).Trim()
        Assert.ExitCode 0 $templateRemove "template remove exact release name"
        Assert.False (Test-Path -LiteralPath $baseTemplate)
        Assert.True (Test-Path -LiteralPath $monoTemplate -PathType Container)
        Assert.ExitCode 0 $remove "remove exact release name"
        Assert.False (Test-Path -LiteralPath $base.InstallationPath)
        Assert.True (Test-Path -LiteralPath $patch.InstallationPath)
        Assert.True (Test-Path -LiteralPath $mono.InstallationPath)
        Assert.ContainsAll @((Json $list.Stdout).name) $patch.Name $mono.Name
    }

    Test "set resolves the host target when a release has multiple platform records" {
        Use-ComparisonFixtures
        $base = Add-FixtureInstallation "4.5-stable"
        $patch = Add-FixtureInstallation "4.5.1-stable" -Default
        $otherTarget = if ($base.Target -eq "linux.x86_64") { "macos.universal" } else { "linux.x86_64" }
        $extraRelease = Join-Path $Context.FgvmRootPath "installations/4.5.2-stable-standard/$otherTarget"
        $extraTarget = Join-Path (Split-Path -Parent $base.InstallationPath) $otherTarget
        New-Item -ItemType Directory -Path $extraTarget, $extraRelease | Out-Null

        $exact = Run "set" $base.Name
        Assert.ExitCode 0 $exact "set the exact release with two platform records"
        $default = Run "which"
        Assert.ExitCode 0 $default "which after selecting the host installation"
        Assert.Equal ([System.IO.Path]::GetFullPath($base.ExecutablePath)) ([System.IO.Path]::GetFullPath($default.Stdout.Trim()))

        $fuzzy = Run "set" "4.5"
        Assert.ExitCode 1 $fuzzy "set with two distinct host installations"
        Assert.Contains $base.Name ($fuzzy.Stdout + $fuzzy.Stderr)
        Assert.Contains $patch.Name ($fuzzy.Stdout + $fuzzy.Stderr)
        Assert.NotContains "4.5.2-stable-standard" ($fuzzy.Stdout + $fuzzy.Stderr)
    }

    Test "conflicting runtime terms leave editors and templates installed" {
        Use-ComparisonFixtures
        $templatesRoot = Join-Path $Context.RootPath "godot-export-templates"
        $environment = @{ FGVM_GODOT_EXPORT_TEMPLATES_DIR = $templatesRoot }
        $standard = Add-FixtureInstallation "4.5-stable" -Default
        $mono = Add-FixtureInstallation "4.5-stable" "mono"
        foreach ($installation in @($standard, $mono)) {
            $install = Run -Environment $environment -Arguments @("template", "install", $installation.Name)
            Assert.ExitCode 0 $install "install export templates"
        }

        $editor = Run "r" "4.5" "mono" "standard"
        $template = Run -Environment $environment -Arguments @("t", "r", "4.5", "mono", "standard")

        Assert.ExitCode 2 $editor "reject conflicting editor removal query"
        Assert.ExitCode 2 $template "reject conflicting template removal query"
        Assert.Contains "runtime" $editor.Stderr
        Assert.Contains "runtime" $template.Stderr
        $registry = Manifest.From $Context.InstallationsPath
        Assert.Equal $standard.Key $registry["default"]
        foreach ($installation in @($standard, $mono)) {
            Assert.Contains $installation.Key $registry["installations"].Keys
            Assert.True (Test-Path -LiteralPath $installation.InstallationPath)
        }
        Assert.True (Test-Path -LiteralPath (Join-Path $templatesRoot "4.5.stable"))
        Assert.True (Test-Path -LiteralPath (Join-Path $templatesRoot "4.5.stable.mono"))
    }

    Test "latest ignores foreign editors and exact removal preserves the foreign target" {
        Use-ComparisonFixtures
        $native = Add-FixtureInstallation "4.5-stable"
        $otherTarget = if ($native.Target -eq "linux.x86_64") { "macos.universal" } else { "linux.x86_64" }
        $foreignPatch = Join-Path $Context.FgvmRootPath "installations/4.5.1-stable-standard/$otherTarget"
        $foreignBase = Join-Path (Split-Path -Parent $native.InstallationPath) $otherTarget
        New-Item -ItemType Directory -Path $foreignPatch, $foreignBase | Out-Null

        $which = Run "which" "latest"
        $set = Run "set" "latest"
        $local = Run -Cwd $Context.WorkPath "local" "latest"

        Assert.ExitCode 0 $which "resolve latest installed version on this host"
        Assert.Equal ([System.IO.Path]::GetFullPath($native.ExecutablePath)) ([System.IO.Path]::GetFullPath($which.Stdout.Trim()))
        Assert.ExitCode 0 $set "set latest installed version on this host"
        Assert.Equal $native.Key (Manifest.From $Context.InstallationsPath)["default"]
        Assert.ExitCode 0 $local "pin latest installed version on this host"
        Assert.Equal $native.Name (File.Read (Join-Path $Context.WorkPath ".fgvm-version")).Trim()

        $remove = Run "r" "4.5-stable"
        Assert.ExitCode 0 $remove "remove only the host target"
        Assert.False (Test-Path -LiteralPath $native.InstallationPath)
        Assert.True (Test-Path -LiteralPath $foreignBase)
        Assert.True (Test-Path -LiteralPath $foreignPatch)
    }

    foreach ($case in @(
        @{ Query = @("4.5-stable-mono"); Release = "4.5-stable" },
        @{ Query = @("4.5", "mono"); Release = "4.5.1-stable" },
        @{ Query = @("latest", "mono"); Release = "4.6.2-stable" }
    )) {
        Test "Mono search '$($case.Query -join ' ')' returns a reusable release name" {
            Use-ComparisonFixtures
            $standard = Add-FixtureInstallation $case.Release -Default
            $search = Run -Arguments (@("search", "--json") + $case.Query)
            Assert.ExitCode 0 $search "search for Mono"
            $name = @((Json $search.Stdout).name)[0]
            Assert.Equal "$($case.Release)-mono" $name

            $install = Run "install" $name
            Assert.ExitCode 0 $install "install the displayed release name"
            $installed = Run "list" "--json"
            Assert.ExitCode 0 $installed "list after installing Mono"
            Assert.ContainsAll @((Json $installed.Stdout).name) $name $standard.Name

            $remove = Run "remove" $name
            Assert.ExitCode 0 $remove "remove the displayed release name"
            $remaining = Run "list" "--json"
            Assert.ExitCode 0 $remaining "list after removing Mono"
            Assert.Equal @($standard.Name) @((Json $remaining.Stdout).name)
        }
    }

    Test "which and local honor the runtime of installed releases" {
        Use-ComparisonFixtures
        Add-FixtureInstallation "4.5.1-stable" -Default | Out-Null
        $mono = Add-FixtureInstallation "4.5-stable" "mono"
        $projectPath = Join-Path $Context.WorkPath "installed-runtime-project"
        New-Item -ItemType Directory -Path $projectPath -Force | Out-Null

        $latest = Run "which" "latest" "mono"
        $fuzzy = Run "which" "4.5" "mono"
        $local = Run -Cwd $projectPath "local" "latest" "mono"
        $list = Run "list" "--json"

        Assert.ExitCode 0 $latest "fgvm which latest mono"
        Assert.ExitCode 0 $fuzzy "fgvm which 4.5 mono"
        Assert.Equal ([System.IO.Path]::GetFullPath($mono.ExecutablePath)) ([System.IO.Path]::GetFullPath($latest.Stdout.Trim()))
        Assert.Equal ([System.IO.Path]::GetFullPath($mono.ExecutablePath)) ([System.IO.Path]::GetFullPath($fuzzy.Stdout.Trim()))
        Assert.ExitCode 0 $local "fgvm local latest mono"
        Assert.Equal $mono.Name (File.Read (Join-Path $projectPath ".fgvm-version")).Trim()
        Assert.ExitCode 0 $list "fgvm list --json"
        Assert.Equal 2 @((Json $list.Stdout).name).Count
    }

    Test "removing and reinstalling a searched Mono release preserves the project pin and default" {
        Use-ComparisonFixtures
        $standard = Add-FixtureInstallation "4.5.1-stable" -Default
        $project = Join-Path $Context.WorkPath "pinned project"
        New-Item -ItemType Directory -Path $project | Out-Null
        $versionPath = Join-Path $project ".fgvm-version"

        $search = Run "s" "--json" "MONO" "4.5" "STABLE"
        Assert.ExitCode 0 $search "find the latest 4.5 Mono patch"
        $name = @((Json $search.Stdout).name)[0]
        Assert.Equal "4.5.1-stable-mono" $name

        $install = Run "i" $name
        Assert.ExitCode 0 $install "install the displayed name"
        $local = Run -Cwd $project "local" "mono" "LATEST"
        Assert.ExitCode 0 $local "pin the installed Mono release"
        Assert.Equal $name (File.Read $versionPath).Trim()

        $setMono = Run "set" $name
        Assert.ExitCode 0 $setMono "set Mono as default"
        Assert.Equal $name ((Manifest.From $Context.InstallationsPath)["default"] -split "@")[0]
        $setStandard = Run "set" $standard.Name
        Assert.ExitCode 0 $setStandard "restore the Standard default"
        $which = Run -Cwd $project "which"
        Assert.ExitCode 0 $which "resolve the project pin over the global default"
        $monoExecutable = [System.IO.Path]::GetFullPath($which.Stdout.Trim())
        Assert.Contains $name $monoExecutable
        Assert.True (File.Exists $monoExecutable)

        $remove = Run "r" $name
        Assert.ExitCode 0 $remove "remove the pinned Mono release"
        Assert.False (File.Exists $monoExecutable)
        Assert.Equal $name (File.Read $versionPath).Trim()
        $missing = Run -Cwd $project "which"
        Assert.ExitCode 1 $missing "a missing pin must not resolve to the global default"
        Assert.Equal $standard.Key (Manifest.From $Context.InstallationsPath)["default"]

        $reinstall = Run "i" $name
        Assert.ExitCode 0 $reinstall "reinstall the pinned release"
        $restored = Run -Cwd $project "which"
        Assert.ExitCode 0 $restored "resolve the restored pin"
        Assert.Equal $monoExecutable ([System.IO.Path]::GetFullPath($restored.Stdout.Trim()))
        Assert.True (File.Exists $monoExecutable)
        Assert.Equal $standard.Key (Manifest.From $Context.InstallationsPath)["default"]
    }

    Test "a searched release name installs and removes the same release" {
        Use-ComparisonFixtures
        $patch = Add-FixtureInstallation "4.5.1-stable" -Default

        $search = Run "search" "--json" "4.5-stable"
        $install = Run "install" "4.5-stable"
        $installed = Run "list" "--json"
        $remove = Run "remove" "4.5-stable"
        $remaining = Run "list" "--json"

        Assert.ExitCode 0 $search "search the base release name"
        Assert.Equal @("4.5-stable") @((Json $search.Stdout) | ForEach-Object { $_.name })
        Assert.ExitCode 0 $install "install the base release name"
        Assert.Contains "4.5-stable-standard" $install.Stdout
        Assert.ContainsAll @((Json $installed.Stdout).name) "4.5-stable-standard" $patch.Name
        Assert.ExitCode 0 $remove "remove the base release name"
        Assert.Equal @($patch.Name) @((Json $remaining.Stdout).name)
    }

    Test "a failed exact release name does not offer an installed patch" {
        Use-ComparisonFixtures
        $patch = Add-FixtureInstallation "4.5.1-stable" -Default
        $projectPath = Join-Path $Context.WorkPath "failed-exact-name"
        New-Item -ItemType Directory -Path $projectPath -Force | Out-Null

        $fixtureRoot = Split-Path -Parent $Context.FixtureManifestPath
        $manifest = Manifest.From $Context.FixtureManifestPath
        foreach ($artifact in $manifest["artifacts"]) {
            $artifact["zipPath"] = [System.IO.Path]::GetFullPath($artifact["zipPath"], $fixtureRoot)
            if ($artifact["releaseName"] -eq "4.5-stable" -and $artifact["runtime"] -eq "standard") {
                $artifact["zipPath"] = Join-Path $Context.WorkPath "missing-exact-name.zip"
            }
        }
        $failedManifest = Join-Path $Context.WorkPath "failed-exact-name-manifest.json"
        Manifest.Write $failedManifest $manifest

        $local = Run -Cwd $projectPath -Environment @{ FGVM_INTEGRATION_FIXTURE_MANIFEST = $failedManifest } -Arguments @("local", "4.5-stable")
        $output = $local.Stdout + $local.Stderr

        Assert.ExitCode 1 $local "failed exact release-name installation"
        Assert.NotContains "Choose from installed" $output
        Assert.False (File.Exists (Join-Path $projectPath ".fgvm-version"))
        Assert.True (Test-Path -LiteralPath $patch.InstallationPath)
    }

    foreach ($pin in @("", "4.5", "4.5-stable", "4.7-dev-mono")) {
        Test "invalid pin '$pin' never falls back to project detection or the default" {
            $installed = Add-FixtureInstallation "4.5-stable" -Default
            $projectPath = Join-Path $Context.WorkPath "invalid-pin"
            New-Item -ItemType Directory -Path $projectPath -Force | Out-Null
            $versionPath = Join-Path $projectPath ".fgvm-version"
            Set-Content -LiteralPath $versionPath -Value $pin -NoNewline
            Set-Content -LiteralPath (Join-Path $projectPath "project.godot") -Value 'config/features=PackedStringArray("4.5")' -NoNewline

            foreach ($arguments in @(@("local"), @("which"), @("godot", "--attached", "--args", "--version"))) {
                $result = Run -Cwd $projectPath -Arguments $arguments

                Assert.ExitCode $(if ($arguments[0] -eq "local") { 78 } else { 1 }) $result "invalid project pin"
                Assert.Contains ".fgvm-version" $result.Stderr
                Assert.Contains $(if ($pin -eq "4.5-stable") { "requires a runtime" } else { "triplet" }) $result.Stderr
                Assert.Equal "" $result.Stdout.Trim()
                Assert.True ([System.IO.File]::ReadAllText($versionPath) -ceq $pin) "Invalid pins must not be rewritten"
                Assert.False (File.Exists $installed.MockInvocationPath)
            }

            $repair = Run -Cwd $projectPath "local" $installed.Name
            Assert.ExitCode 0 $repair "explicit local query repairs an invalid pin"
            Assert.Equal $installed.Name (File.Read $versionPath).Trim()
        }
    }
}
