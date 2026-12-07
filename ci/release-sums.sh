#!/usr/bin/env bash
set -euo pipefail
tag=${1:?usage: release-sums.sh <tag> [--dry-run]}
dry=${2:-}
repo=${GITHUB_REPOSITORY:-lachydotmcg/capri-desktop}
ci=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/assets" "$work/sums"
fetch() {
    local id
    id=$(awk -v n="$1" 'substr($0, index($0, " ") + 1) == n { print $1; exit }' "$work/listing")
    gh api -H 'Accept: application/octet-stream' "repos/$repo/releases/assets/$id" > "$2"
}

if ! [[ "$tag" =~ ^[A-Za-z0-9._-]+$ ]]; then
    echo "::error::$tag isn't a tag name."
    exit 1
fi
gh api "repos/$repo/releases?per_page=100" --paginate --jq ".[] | select(.tag_name == \"$tag\") | .id" | head -n1 > "$work/release"
release=$(cat "$work/release")
if [ -z "$release" ]; then
    echo "::error::No release has the tag $tag."
    exit 1
fi
gh api "repos/$repo/releases/$release/assets?per_page=100" --paginate --jq '.[] | "\(.id) \(.name)"' > "$work/listing"
cut -d' ' -f2- "$work/listing" > "$work/names"
grep -Fvx 'SHA256SUMS.txt' "$work/names" | LC_ALL=C sort > "$work/files" || true
if [ ! -s "$work/files" ]; then
    echo "::error::$tag has no assets to check."
    exit 1
fi
windows=(Capri-Setup.exe Capri.exe CapriCore.dll)
split=false
version=
if [[ "$tag" =~ ^[vV]?([0-9]+\.[0-9]+(\.[0-9]+){0,2})(-[A-Za-z0-9._-]+)?$ ]]; then
    version=${BASH_REMATCH[1]}
fi
if [[ "$version" =~ ^0*[1-9][0-9]*\. ]] || grep -Fixq CapriCore.dll "$work/files"; then
    split=true
    for name in "${windows[@]}"; do
        if ! grep -Fxq "$name" "$work/files" || [ "$(grep -Fixc "$name" "$work/files")" -ne 1 ]; then
            echo "::error::$tag must have exactly one $name for Windows setup and updates."
            exit 1
        fi
    done
elif ! grep -Fxq Capri-Setup.exe "$work/files"; then
    echo "::warning::$tag has no Capri-Setup.exe."
fi
for want in Capri-mac-apple-silicon.zip Capri-mac-intel.zip Capri-linux-x64.AppImage Capri-linux-x64.tar.gz; do
    grep -Fxq "$want" "$work/files" || echo "::warning::$tag has no $want."
done

while IFS= read -r name; do
    fetch "$name" "$work/assets/$name"
done < "$work/files"
if "$split"; then
    for name in Capri-Setup.exe Capri.exe; do
        if ! cmp -s "$ci/../assets/starter/$name" "$work/assets/$name"; then
            echo "::error::$tag's $name differs from the file in assets/starter."
            exit 1
        fi
    done
    pwsh -NoProfile -NonInteractive -File "$ci/check-windows-core.ps1" "$work/assets/CapriCore.dll" "$version"
fi
while IFS= read -r name; do
    hash=$(sha256sum -- "$work/assets/$name" | cut -c1-64)
    echo "$hash $name"
done < "$work/files" > "$work/made"

if grep -Fxq 'SHA256SUMS.txt' "$work/names"; then
    fetch SHA256SUMS.txt "$work/sums/SHA256SUMS.txt"
    sed -E 's/\r$//; s/^([0-9a-fA-F]{64})[ \t]+\*?/\1 /' "$work/sums/SHA256SUMS.txt" | grep -E '^[0-9a-fA-F]{64} ' | awk '{ print tolower($1) " " substr($0, 66) }' | LC_ALL=C sort -k2 > "$work/have"
    LC_ALL=C sort -k2 "$work/made" > "$work/want"
    if diff -u "$work/want" "$work/have" > "$work/diff"; then
        echo "SHA256SUMS.txt on $tag matches all $(wc -l < "$work/want") assets."
        cat "$work/made"
        exit 0
    fi
    echo "::error::SHA256SUMS.txt on $tag doesn't match its assets. Left as it is; check the files, delete SHA256SUMS.txt and run this again to rebuild it."
    cat "$work/diff"
    exit 1
fi

cp "$work/made" "$work/SHA256SUMS.txt"
cat "$work/SHA256SUMS.txt"
if [ "$dry" = "--dry-run" ]; then
    echo "Dry run: SHA256SUMS.txt not uploaded."
    exit 0
fi
gh api -X POST "https://uploads.github.com/repos/$repo/releases/$release/assets?name=SHA256SUMS.txt" -H 'Content-Type: text/plain' --input "$work/SHA256SUMS.txt" --jq .browser_download_url
echo "Uploaded SHA256SUMS.txt for $(wc -l < "$work/made") assets to $tag."
