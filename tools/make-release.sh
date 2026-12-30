#!/usr/bin/env bash
#
# Builds, tests and packs a release of MMD Path Updater.
#
#   tools/make-release.sh
#
# Result, inside dist/ (which git ignores):
#   MmdPathUpdater-<version>/       the program and the documents for users
#   MmdPathUpdater-<version>.zip    the same, as one file to hand out
#
# Nothing is uploaded or published; that stays a decision for a person.
# Run it from Git Bash on Windows. See docs/DEVELOPING.md, "Releasing".

set -euo pipefail
cd "$(dirname "$0")/.."

version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
if [ -z "$version" ]; then
    echo "No <Version> found in Directory.Build.props." >&2
    exit 1
fi

name="MmdPathUpdater-$version"
out="dist/$name"
exe="src/MmdPathUpdater.App/bin/Release/net48/MmdPathUpdater.exe"

echo "== Building $name"
dotnet build MmdPathUpdater.sln -c Release --nologo -v quiet

echo "== Testing"
dotnet test MmdPathUpdater.sln -c Release --no-build --nologo -v quiet

echo "== Collecting"
if ! grep -q "^## $version" CHANGELOG.md; then
    echo "CHANGELOG.md has no entry for $version. Add one first." >&2
    exit 1
fi

# Empty the folder instead of removing it: the folder itself may be open in
# Explorer, or the program may be running from it, and then it cannot be removed.
rm -f "dist/$name.zip"
mkdir -p "$out"
find "$out" -mindepth 1 -delete
cp "$exe" "$out/"
cp docs/USER-GUIDE.md docs/USER-GUIDE.zh-TW.md docs/USER-GUIDE.ja.md docs/TERMS.md docs/TERMS.zh-TW.md docs/TERMS.ja.md CHANGELOG.md THIRD-PARTY-NOTICES.md "$out/"
cp -r docs/images "$out/"                        # the pictures in the user guides
cp tools/Uninstall.cmd "$out/"
if [ -f LICENSE ]; then
    cp LICENSE "$out/"
else
    echo "   Note: there is no LICENSE file yet. Add one before publishing."
fi

# The program must be the only thing it needs: one file, nothing beside it.
extra=$(find "$(dirname "$exe")" -type f ! -name "MmdPathUpdater.exe" | wc -l)
if [ "$extra" -ne 0 ]; then
    echo "The build folder holds more than the one exe. A release must be a single file." >&2
    exit 1
fi

# With LF line endings Windows runs pieces of lines, which must never happen to a
# script that deletes files.
if [ "$(wc -l < "$out/Uninstall.cmd")" -ne "$(tr -cd '\r' < "$out/Uninstall.cmd" | wc -c)" ]; then
    echo "tools/Uninstall.cmd must have Windows (CR LF) line endings." >&2
    exit 1
fi

# The uninstall script removes files by name, so it must know every one of them.
while IFS= read -r file; do
    if ! grep -qF "$file" "$out/Uninstall.cmd"; then
        [ "$file" = "Uninstall.cmd" ] && continue    # it removes itself
        echo "tools/Uninstall.cmd does not remove $file. Add it there." >&2
        exit 1
    fi
done < <(find "$out" -type f -printf '%f\n')

echo "== Packing"
wintar="/c/Windows/System32/tar.exe"            # ships with Windows 10 and 11, and writes .zip
if [ -x "$wintar" ]; then
    "$wintar" -a -c -f "dist/$name.zip" -C dist "$name"
else
    echo "   Note: Windows tar was not found, so no .zip was made. The folder is complete."
fi

echo
echo "Done: $out"
ls -1 "$out" | sed 's/^/   /'
echo
echo "Checksums (SHA-256), for the release notes:"
(cd dist && sha256sum "$name/MmdPathUpdater.exe" $( [ -f "$name.zip" ] && echo "$name.zip" )) | sed 's/^/   /'
