#!/bin/bash
set -euo pipefail

PACKAGE_ID="Cratis.Cli"
PROJECT_DIR="Source/Cli"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

cd "$SCRIPT_DIR"

# Pack into a private directory so that only the package built here can be installed.
PACK_DIR="$(mktemp -d "${TMPDIR:-/tmp}/cratis-cli-install.XXXXXX")"
trap 'rm -rf "$PACK_DIR"' EXIT

# A unique pre-release suffix makes every build a distinct version, so that rebuilding replaces the installed tool.
SUFFIX="local.$(date -u +%Y%m%d%H%M%S)"

echo "Packing $PACKAGE_ID..."
dotnet pack "$PROJECT_DIR" -o "$PACK_DIR" -p:VersionSuffix="$SUFFIX"

NUPKGS=()
for candidate in "$PACK_DIR/${PACKAGE_ID}".*.nupkg; do
    [ -e "$candidate" ] && NUPKGS+=("$candidate")
done
if [ "${#NUPKGS[@]}" -ne 1 ]; then
    echo "Error: Expected exactly one ${PACKAGE_ID} .nupkg in the build output, found ${#NUPKGS[@]}"
    exit 1
fi

VERSION="$(basename "${NUPKGS[0]}" .nupkg)"
VERSION="${VERSION#"${PACKAGE_ID}".}"
echo "Built version: $VERSION"

# Update installs when the tool is absent and keeps the existing tool in place if the new package cannot be installed.
# The build is usually a lower version than a released tool, so downgrades must be allowed.
echo "Installing from local package..."
dotnet tool update --global "$PACKAGE_ID" --version "$VERSION" --source "$PACK_DIR" --allow-downgrade

echo ""
echo "Done! Run 'cratis' to verify."

echo ""
echo "Installing shell completions..."
cratis completions install --force || true
echo "If completions were just installed, restart your shell or run: source ~/.zshrc (or ~/.bashrc)"
