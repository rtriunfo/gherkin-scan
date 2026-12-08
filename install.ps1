# Installs or updates gherkin-scan as a global dotnet tool, and copies the gherkin-review skill to
# ~/.claude/skills and ~/.copilot/skills so it is available while any other project is open.
#
# Usage: ./install.ps1   (Windows PowerShell 5.1 or PowerShell 7+)
$ErrorActionPreference = 'Stop'

$repo = $PSScriptRoot
$artifacts = Join-Path $repo 'artifacts'

function Invoke-Checked([string] $what, [scriptblock] $command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what failed with exit code $LASTEXITCODE." }
}

# A unique pre-release suffix per install. Reinstalling an unchanged version would make NuGet reuse its
# cached copy of the old build, and "dotnet tool update" does nothing when the version is the same.
[xml] $props = Get-Content -Raw (Join-Path $repo 'Directory.Build.props')
$prefix = @($props.Project.PropertyGroup | ForEach-Object { $_.VersionPrefix } | Where-Object { $_ })[0]
$suffix = 'local.' + (Get-Date).ToUniversalTime().ToString('yyyyMMddHHmmss')
$version = "$prefix-$suffix"

Write-Host "Packing gherkin-scan $version"
if (Test-Path $artifacts) { Remove-Item -Recurse -Force $artifacts }
$project = Join-Path $repo 'src/GherkinScan.Cli/GherkinScan.Cli.csproj'
Invoke-Checked 'dotnet pack' { dotnet pack $project -c Release --nologo "-p:VersionSuffix=$suffix" -o $artifacts }

Write-Host 'Installing the global tool'
try { dotnet tool uninstall --global gherkin-scan *> $null } catch { }
Invoke-Checked 'dotnet tool install' { dotnet tool install --global gherkin-scan --version $version --add-source $artifacts }

$source = Join-Path $repo '.claude/skills/gherkin-review'
foreach ($skills in @((Join-Path $HOME '.claude/skills'), (Join-Path $HOME '.copilot/skills'))) {
    New-Item -ItemType Directory -Force -Path $skills | Out-Null
    $target = Join-Path $skills 'gherkin-review'
    if (Test-Path $target) { Remove-Item -Recurse -Force $target }
    Copy-Item -Recurse $source $target
    Write-Host "Skill installed: $target"
}

$tools = Join-Path $HOME '.dotnet/tools'
$onPath = ($env:PATH -split [IO.Path]::PathSeparator) | Where-Object { $_.TrimEnd('\', '/') -eq $tools.TrimEnd('\', '/') }
if (-not $onPath) {
    Write-Host "Note: $tools is not on your PATH. Add it and open a new terminal."
}

Invoke-Checked 'gherkin-scan --list-rules' { & (Join-Path $tools 'gherkin-scan') --list-rules | Out-Null }
Write-Host "Done: gherkin-scan $version"
