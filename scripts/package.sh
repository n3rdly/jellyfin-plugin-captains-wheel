#!/usr/bin/env bash
# Builds the plugin with jprm, Jellyfin's packaging tool, and creates in artifacts/:
#   <name>_<version>.zip   for a plugin repository. jprm derives the name from the one in build.yaml
#   captains-wheel.tar.gz  for manual installation, with the folder that Jellyfin expects
set -euo pipefail
cd "$(dirname "$0")/.."

if ! command -v jprm > /dev/null; then
    echo "jprm is missing. Install it with: pip install jprm==1.1.0" >&2
    exit 1
fi

version=$(sed -n 's/^version: "\(.*\)"$/\1/p' build.yaml)
if [[ -z "$version" ]] || ! grep -q "<Version>$version</Version>" Directory.Build.props; then
    echo "The versions in build.yaml and Directory.Build.props have to be the same." >&2
    exit 1
fi

mkdir -p artifacts
package=$(jprm plugin build . --output artifacts | tail -n 1)

staging=$(mktemp -d)
folder="$(sed -n 's/^name: "\(.*\)"$/\1/p' build.yaml)_$version"
python3 -m zipfile -e "$package" "$staging/$folder"
tar -czf artifacts/captains-wheel.tar.gz --owner=0 --group=0 -C "$staging" "$folder"
echo "Created artifacts/captains-wheel.tar.gz (version $version)"
