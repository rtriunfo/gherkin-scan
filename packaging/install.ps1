# Installs or updates gherkin-scan and its gherkin-review skill for the current user, from an extracted
# release archive. Needs no administrator rights. To install from source instead, use install.ps1 in the
# root of the repository.
#
# Usage: ./install.ps1 [-Uninstall]   (Windows PowerShell 5.1 or PowerShell 7+)
param([switch] $Uninstall)
$ErrorActionPreference = 'Stop'

$target = Join-Path $env:LOCALAPPDATA 'Programs\gherkin-scan'
$exe = Join-Path $target 'gherkin-scan.exe'
$old = "$exe.old"
$marker = Join-Path $target 'installed-from-archive.txt'
$skillFolders = @((Join-Path $env:USERPROFILE '.claude\skills'), (Join-Path $env:USERPROFILE '.copilot\skills'))

# Edits the user PATH in the registry without expanding entries such as %USERPROFILE%\bin.
function Set-UserPathEntry([bool] $present) {
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Environment')
    try {
        $before = [string] $key.GetValue('Path', '', [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
        $entries = @($before -split ';' | Where-Object { $_ -and $_.TrimEnd('\') -ne $target })
        if ($present) { $entries += $target }
        $after = $entries -join ';'
        if ($after -eq $before) { return }
        $key.SetValue('Path', $after, [Microsoft.Win32.RegistryValueKind]::ExpandString)
    }
    finally { $key.Close() }
    # Setting any user variable tells running programs, such as Explorer, that the environment changed.
    [Environment]::SetEnvironmentVariable('GHERKIN_SCAN_REFRESH', [NullString]::Value, 'User')
}

if ($Uninstall) {
    foreach ($file in @($exe, $old, $marker)) {
        if (Test-Path -LiteralPath $file) { Remove-Item -Force -LiteralPath $file }
    }
    $folders = @((Join-Path $target '.update')) + @($skillFolders | ForEach-Object { Join-Path $_ 'gherkin-review' })
    foreach ($folder in $folders) {
        if (Test-Path -LiteralPath $folder) { Remove-Item -Recurse -Force -LiteralPath $folder }
    }
    if ((Test-Path -LiteralPath $target) -and -not (Get-ChildItem -Force -LiteralPath $target)) { Remove-Item -Force -LiteralPath $target }
    Set-UserPathEntry $false
    Write-Host 'Removed gherkin-scan and the gherkin-review skill'
    exit 0
}

if (Test-Path -LiteralPath (Join-Path $env:USERPROFILE '.dotnet\tools\gherkin-scan.exe')) {
    Write-Host 'gherkin-scan is already installed as a .NET tool. Remove it first, then run this again:'
    Write-Host '  dotnet tool uninstall --global gherkin-scan'
    exit 1
}

# Find out before changing anything if a security policy blocks the program.
$source = Join-Path $PSScriptRoot 'gherkin-scan.exe'
$version = $null
try { $version = & $source --version } catch { Write-Host $_.Exception.Message }
if (-not $version -or $LASTEXITCODE -ne 0) {
    Write-Host 'This gherkin-scan does not run on this computer. Nothing was changed.'
    exit 1
}

New-Item -ItemType Directory -Force -Path $target | Out-Null
if (Test-Path -LiteralPath $old) { Remove-Item -Force -LiteralPath $old }
$replacing = Test-Path -LiteralPath $exe
# A running program cannot be overwritten, but it can be renamed.
if ($replacing) { Move-Item -LiteralPath $exe -Destination $old }
try { Copy-Item -LiteralPath $source -Destination $exe }
catch {
    if ($replacing) { Move-Item -Force -LiteralPath $old -Destination $exe }
    throw
}
if ($replacing) { Remove-Item -Force -LiteralPath $old -ErrorAction SilentlyContinue }
Set-Content -LiteralPath $marker -Encoding Ascii -Value 'Installed by the gherkin-scan archive installer. gherkin-scan --update needs this file.'

foreach ($skills in $skillFolders) {
    New-Item -ItemType Directory -Force -Path $skills | Out-Null
    $skill = Join-Path $skills 'gherkin-review'
    if (Test-Path -LiteralPath $skill) { Remove-Item -Recurse -Force -LiteralPath $skill }
    Copy-Item -Recurse -LiteralPath (Join-Path $PSScriptRoot 'skill\gherkin-review') -Destination $skill
    Write-Host "Skill installed: $skill"
}

Set-UserPathEntry $true
if (($env:PATH -split ';') -notcontains $target) { $env:PATH = "$env:PATH;$target" }
Write-Host "Done: gherkin-scan $version"
Write-Host 'Open a new terminal, and restart any editor that should find gherkin-scan.'
exit 0
