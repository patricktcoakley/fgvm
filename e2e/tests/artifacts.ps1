Set-StrictMode -Version Latest

function Read-SelectedArtifactTarget {
    if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        $lines = Get-Content -LiteralPath $Context.SelectedArtifactPath
        $urlLine = $lines | Where-Object { $_.StartsWith('URL=') } | Select-Object -First 1

        if (-not $urlLine) {
            throw "Windows selected-version shortcut does not contain a URL."
        }

        return ([uri] $urlLine.Substring(4)).LocalPath
    }

    (Get-Item -LiteralPath $Context.SelectedArtifactPath -Force).LinkTarget
}

Suite "launch artifacts" {
    Test "set creates a working PATH shim and selected-version artifact" {
        $seeded = Add-FixtureInstallation "4.6.2-stable"

        $set = Run "set" "4.6"

        Assert.ExitCode 0 $set "fgvm set 4.6"
        Assert.True (Test-Path -LiteralPath $Context.ShimPath -PathType Leaf) "set should create the stable Godot shim."
        Assert.True (Test-Path -LiteralPath $Context.SelectedArtifactPath) "set should create the selected-version artifact."
        Assert.Equal ([System.IO.Path]::GetFullPath($seeded.ShortcutTargetPath)) ([System.IO.Path]::GetFullPath((Read-SelectedArtifactTarget)))

        if (-not [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
            $mode = [System.IO.File]::GetUnixFileMode($Context.ShimPath)
            Assert.True $mode.HasFlag([System.IO.UnixFileMode]::UserExecute) "The generated shim should be executable."
        }

        $invocationPath = $seeded.MockInvocationPath
        $shim = Invoke-GodotShim -Arguments @("--fgvm-mock-delay-ms", "1000", "shim-probe")

        Assert.ExitCode 0 $shim "Godot PATH shim"
        File.WaitFor $invocationPath
        $invocation = Read-MockInvocation $invocationPath
        Process.WaitForExit $invocation.ProcessId
        Assert.Contains $seeded.RelativePath $invocation.BaseDirectory
        Assert.Equal @("shim-probe") @($invocation.Arguments)
    }

    Test "switching versions updates the artifact and shim selection" {
        $stable = Add-FixtureInstallation "4.6.2-stable"
        $older = Add-FixtureInstallation "4.5-stable"

        Assert.ExitCode 0 (Run "set" "4.6") "fgvm set 4.6"
        Assert.Equal ([System.IO.Path]::GetFullPath($stable.ShortcutTargetPath)) ([System.IO.Path]::GetFullPath((Read-SelectedArtifactTarget)))

        Assert.ExitCode 0 (Run "set" "4.5") "fgvm set 4.5"
        Assert.Equal ([System.IO.Path]::GetFullPath($older.ShortcutTargetPath)) ([System.IO.Path]::GetFullPath((Read-SelectedArtifactTarget)))

        $invocationPath = $older.MockInvocationPath
        $shim = Invoke-GodotShim -Arguments @("--fgvm-mock-delay-ms", "1000", "switch-probe")

        Assert.ExitCode 0 $shim "Godot PATH shim after switching versions"
        File.WaitFor $invocationPath
        $invocation = Read-MockInvocation $invocationPath
        Process.WaitForExit $invocation.ProcessId
        Assert.Contains $older.RelativePath $invocation.BaseDirectory
        Assert.NotContains $stable.RelativePath $invocation.BaseDirectory
    }

    Test "the shim finds fgvm on PATH after an upgrade moves the executable" {
        Add-FixtureInstallation "4.6.2-stable" | Out-Null
        $oldDirectory = Join-Path $Context.WorkPath 'old package %tools%''s'
        $newDirectory = Join-Path $Context.WorkPath "new package"
        New-Item -ItemType Directory -Path $oldDirectory, $newDirectory | Out-Null
        $command = if ($IsWindows) { "fgvm.exe" } else { "fgvm" }
        $oldExecutable = Join-Path $oldDirectory $command
        $testHost = $Context.FgvmPath
        Copy-Item -LiteralPath $testHost -Destination $oldExecutable
        $Context.FgvmPath = $oldExecutable
        try {
            Assert.ExitCode 0 (Run "set" "4.6") "create the shim from the old package directory"
        }
        finally {
            $Context.FgvmPath = $testHost
        }
        $originalShim = File.Read $Context.ShimPath
        Assert.ExitCode 0 (Invoke-GodotShim -Arguments @("--version")) "use the original path when fgvm is not on PATH"
        Move-Item -LiteralPath $oldExecutable -Destination $newDirectory

        $shim = Invoke-GodotShim -Environment @{ PATH = $newDirectory } -Arguments @("--version")

        Assert.ExitCode 0 $shim "run the shim after the old path is gone"
        Assert.Equal $originalShim (File.Read $Context.ShimPath)
    }

    Test "the shim prefers fgvm on PATH over a working fallback" {
        $seeded = Add-FixtureInstallation "4.6.2-stable"
        Assert.ExitCode 0 (Run "set" $seeded.Name) "create a shim with a working fallback"
        $pathDirectory = Join-Path $Context.WorkPath "active package"
        New-Item -ItemType Directory -Path $pathDirectory | Out-Null
        $command = if ($IsWindows) { "fgvm.exe" } else { "fgvm" }
        Copy-Item -LiteralPath $seeded.ExecutablePath -Destination (Join-Path $pathDirectory $command)

        $shim = Invoke-GodotShim -Environment @{ PATH = $pathDirectory } -Arguments @("--version")

        Assert.ExitCode 0 $shim "run through the PATH entry"
        $marker = Join-Path $pathDirectory (Split-Path -Leaf $seeded.MockInvocationPath)
        Assert.True (File.Exists $marker) "The shim must use fgvm on PATH when the fallback also exists."
        Assert.Equal @("godot", "--args", "--version") @((Read-MockInvocation $marker).Arguments)
    }

    Test "startup repairs a legacy shim once and preserves the pin and default" {
        $default = Add-FixtureInstallation "4.6.2-stable" -Default
        $pinned = Add-FixtureInstallation "4.5-stable"
        $project = Join-Path $Context.WorkPath "pinned project"
        New-Item -ItemType Directory -Path $project | Out-Null
        $pinPath = Join-Path $project ".fgvm-version"
        Set-Content -LiteralPath $pinPath -Value $pinned.Name -NoNewline
        Assert.ExitCode 0 (Run "set" $default.Name) "write the current registry and shim"
        $missing = Join-Path $Context.WorkPath "missing-fgvm"
        $legacy = if ($IsWindows) {
            @("@echo off", "REM Generated by fgvm. Do not edit.", ('"{0}" godot --args "%*"' -f $missing))
        }
        else {
            @("#!/usr/bin/env sh", "# Generated by fgvm. Do not edit.", ('exec "{0}" godot --args "$*"' -f $missing))
        }
        Set-Content -LiteralPath $Context.ShimPath -Value $legacy

        Assert.ExitCode 0 (Run "--version") "repair the legacy shim during startup"
        $repaired = File.Read $Context.ShimPath
        Assert.NotContains $missing $repaired
        File.SetModifiedAt $Context.ShimPath ([datetime]::new(2020, 1, 1, 0, 0, 0, [DateTimeKind]::Utc))
        $writtenAt = File.ModifiedAt $Context.ShimPath

        $shim = Invoke-GodotShim -Cwd $project -Arguments @("--version")

        Assert.ExitCode 0 $shim "launch the project pin through the repaired shim without fgvm on PATH"
        Assert.True (File.Exists $pinned.MockInvocationPath) "The repaired shim must launch the pinned editor."
        Assert.False (File.Exists $default.MockInvocationPath) "The pinned launch must leave the default editor unused."
        Assert.Equal $pinned.Name (File.Read $pinPath)
        Assert.Equal $default.Key (Manifest.From $Context.InstallationsPath)["default"]
        Assert.Equal $repaired (File.Read $Context.ShimPath)
        Assert.Equal $writtenAt (File.ModifiedAt $Context.ShimPath) "Later invocations must leave the repaired shim in place."
    }

    Test "startup leaves a user-provided shim alone" {
        Add-FixtureInstallation "4.6.2-stable" -Default | Out-Null
        New-Item -ItemType Directory -Path $Context.BinPath -Force | Out-Null
        $body = "user-provided shim"
        Set-Content -LiteralPath $Context.ShimPath -Value $body -NoNewline

        Assert.ExitCode 0 (Run "which") "start fgvm with a user-provided shim"
        Assert.Equal $body (File.Read $Context.ShimPath)
    }

    Test "removing the default clears the selected artifact but keeps the shim" {
        Add-FixtureInstallation "4.6.2-stable" | Out-Null
        Assert.ExitCode 0 (Run "set" "4.6") "fgvm set 4.6"

        $remove = Run "remove" "4.6"

        Assert.ExitCode 0 $remove "fgvm remove 4.6"
        Assert.False (Test-Path -LiteralPath $Context.SelectedArtifactPath) "Removing the default should clear its selected-version artifact."
        Assert.True (Test-Path -LiteralPath $Context.ShimPath -PathType Leaf) "The stable PATH shim should remain installed."
    }
}
