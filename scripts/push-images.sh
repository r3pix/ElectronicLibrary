#!/usr/bin/env bash
# Builds the API and Functions images and pushes them to the registry, tagged with the version of the current commit.
# The version is the commit's git tag: v1.1.0 in git becomes 1.1.0 in the registry.
#
#   git tag v1.1.0 && git push origin v1.1.0
#   scripts/push-images.sh
#
# Needs a running Docker and `az login`. Another registry: ACR=<name> scripts/push-images.sh
set -euo pipefail
cd "$(dirname "$0")/.."

ACR="${ACR:-acrlibrary}"

fail() { echo "Error: $*" >&2; exit 1; }

# Otherwise the image would hold code that the tagged commit doesn't.
[ -z "$(git status --porcelain)" ] || fail "there are uncommitted changes; commit them before building a version."

tags="$(git tag --points-at HEAD | grep -E '^v[0-9]+\.[0-9]+\.[0-9]+$' || true)"
[ -n "$tags" ] || fail "this commit has no version tag. Add one, e.g.: git tag v1.1.0 (latest: $(git tag -l 'v*' --sort=-v:refname | head -1))"
[ "$(echo "$tags" | wc -l)" -eq 1 ] || fail "this commit has several version tags:" $tags

version="${tags#v}"
revision="$(git rev-parse HEAD)"

az acr login --name "$ACR"
repositories="$(az acr repository list --name "$ACR" --output tsv)"

push() {
  local repository="$1" dockerfile="$2"
  local image="$ACR.azurecr.io/$repository:$version" published=""

  # A published version never changes. Skipping it also makes the script safe to repeat after a failed push.
  # If the registry can't be asked, the script stops here rather than risk overwriting one.
  if grep -Fxq "$repository" <<< "$repositories"; then
    published="$(az acr repository show-tags --name "$ACR" --repository "$repository" --output tsv)"
  fi
  if grep -Fxq "$version" <<< "$published"; then
    echo "$image is already in the registry, skipping."
    return
  fi

  echo "Building $image"
  docker buildx build --platform linux/amd64 -f "$dockerfile" -t "$image" \
    --label "org.opencontainers.image.version=$version" \
    --label "org.opencontainers.image.revision=$revision" \
    --push .
}

push elib-api src/ElectronicLibrary.Api/Dockerfile
push elib-functions src/ElectronicLibrary.Functions/Dockerfile

echo "Done: version $version (commit ${revision:0:7})"
