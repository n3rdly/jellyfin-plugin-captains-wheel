#!/usr/bin/env bash
# Creates a GitHub release from artifacts/. The release workflow runs this after package.sh.
#
# The release also gets the manifest of the plugin repository, which lists all versions. Jellyfin reads
# it from the newest release: https://github.com/<owner>/<repo>/releases/latest/download/manifest.json
set -euo pipefail
cd "$(dirname "$0")/.."

version=$(sed -n 's/^version: "\(.*\)"$/\1/p' build.yaml)
tag=v${version%.0}
if [[ "$GITHUB_REF_NAME" != "$tag" ]]; then
    echo "The tag has to be $tag, because build.yaml has version $version." >&2
    exit 1
fi

package=$(basename artifacts/*_"$version".zip)
manifest=artifacts/manifest.json

# Continue the manifest of the last release, so that older versions stay available. If it cannot be
# downloaded this stops, because a new one would drop them.
if [[ $(gh release list --limit 1 --json tagName --jq length) -gt 0 ]]; then
    gh release download --pattern manifest.json --output "$manifest" --clobber
else
    echo "[]" > "$manifest"
fi

jprm repo add --plugin-url "https://github.com/$GITHUB_REPOSITORY/releases/download/$tag/$package" "$manifest" "artifacts/$package"
image=https://raw.githubusercontent.com/$GITHUB_REPOSITORY/$tag/Jellyfin.Plugin.CaptainsWheel/Resources/tv/cover.png
jq --arg image "$image" 'map(.imageUrl = $image)' "$manifest" > "$manifest.tmp"
mv "$manifest.tmp" "$manifest"

gh release create "$tag" "artifacts/$package" "$manifest" artifacts/captains-wheel.tar.gz --verify-tag --title "$tag" \
    --notes "See [CHANGELOG.md](https://github.com/$GITHUB_REPOSITORY/blob/$tag/CHANGELOG.md)."
