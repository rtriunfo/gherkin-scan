#!/bin/sh
# Installs or updates gherkin-scan and its gherkin-review skill for the current user, from an extracted
# release archive. To install from source instead, use install.sh in the root of the repository.
#
# Usage: ./install.sh [--uninstall]
set -eu

here="$(cd "$(dirname "$0")" && pwd)"
target="$HOME/.local/share/gherkin-scan"
exe="$target/gherkin-scan"
bin="$HOME/.local/bin"
link="$bin/gherkin-scan"
marker="$target/installed-from-archive.txt"

case "${1:-}" in
  "") ;;
  --uninstall)
    rm -f "$exe" "$exe.old" "$exe.new" "$marker"
    rm -rf "$target/.update" "$HOME/.claude/skills/gherkin-review" "$HOME/.copilot/skills/gherkin-review"
    if [ -d "$target" ]; then rmdir "$target" 2>/dev/null || true; fi
    if [ "$(readlink "$link" 2>/dev/null || true)" = "$exe" ]; then rm -f "$link"; fi
    echo "Removed gherkin-scan and the gherkin-review skill"
    exit 0 ;;
  *) echo "Usage: ./install.sh [--uninstall]" >&2; exit 2 ;;
esac

if [ -e "$HOME/.dotnet/tools/gherkin-scan" ]; then
  echo "gherkin-scan is already installed as a .NET tool. Remove it first, then run this again:" >&2
  echo "  dotnet tool uninstall --global gherkin-scan" >&2
  exit 1
fi
if [ -e "$link" ] && [ "$(readlink "$link" || true)" != "$exe" ]; then
  echo "$link already exists and was not made by this installer. Move it away first." >&2
  exit 1
fi

if ! version="$("$here/gherkin-scan" --version)"; then
  echo "This gherkin-scan does not run on this computer. Nothing was changed." >&2
  exit 1
fi

mkdir -p "$target" "$bin"
cp "$here/gherkin-scan" "$exe.new"
chmod 755 "$exe.new"
mv -f "$exe.new" "$exe"
echo "Installed by the gherkin-scan archive installer. gherkin-scan --update needs this file." > "$marker"
ln -sf "$exe" "$link"

for skills in "$HOME/.claude/skills" "$HOME/.copilot/skills"; do
  mkdir -p "$skills"
  rm -rf "$skills/gherkin-review"
  cp -R "$here/skill/gherkin-review" "$skills/gherkin-review"
  echo "Skill installed: $skills/gherkin-review"
done

case ":$PATH:" in
  *":$bin:"*) ;;
  *) echo "Note: $bin is not on your PATH. Add it (for example in ~/.zshrc) and open a new terminal." ;;
esac
echo "Done: gherkin-scan $version"
