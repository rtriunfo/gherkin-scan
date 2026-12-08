#!/usr/bin/env sh
# Installs or updates gherkin-scan as a global dotnet tool, and copies the gherkin-review skill to
# ~/.claude/skills and ~/.copilot/skills so it is available while any other project is open.
#
# Usage: ./install.sh
set -eu

repo="$(cd "$(dirname "$0")" && pwd)"
artifacts="$repo/artifacts"

# A unique pre-release suffix per install. Reinstalling an unchanged version would make NuGet reuse its
# cached copy of the old build, and "dotnet tool update" does nothing when the version is the same.
prefix="$(sed -n 's:.*<VersionPrefix>\(.*\)</VersionPrefix>.*:\1:p' "$repo/Directory.Build.props")"
suffix="local.$(date -u +%Y%m%d%H%M%S)"
version="$prefix-$suffix"

echo "Packing gherkin-scan $version"
rm -rf "$artifacts"
dotnet pack "$repo/src/GherkinScan.Cli/GherkinScan.Cli.csproj" -c Release --nologo -p:VersionSuffix="$suffix" -o "$artifacts"

echo "Installing the global tool"
dotnet tool uninstall --global gherkin-scan >/dev/null 2>&1 || true
dotnet tool install --global gherkin-scan --version "$version" --add-source "$artifacts"

for skills in "$HOME/.claude/skills" "$HOME/.copilot/skills"; do
  mkdir -p "$skills"
  rm -rf "$skills/gherkin-review"
  cp -R "$repo/.claude/skills/gherkin-review" "$skills/gherkin-review"
  echo "Skill installed: $skills/gherkin-review"
done

tools="$HOME/.dotnet/tools"
case ":$PATH:" in
  *":$tools:"*) ;;
  *) echo "Note: $tools is not on your PATH. Add it (for example in ~/.zshrc) and open a new terminal." ;;
esac

"$tools/gherkin-scan" --list-rules >/dev/null
echo "Done: gherkin-scan $version"
