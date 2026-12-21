#!/usr/bin/env bash
# Creates a release: checks the working tree, tests (optional), sets the tag vX.Y.Z and pushes it.
# The tag push starts the "Release" workflow on GitHub (image, ZIP bundle, release notes).
#
#   scripts/release.sh patch|minor|major     next version from the latest tag
#   scripts/release.sh 1.2.3                 explicit version
#
# Options: --remote NAME   remote that builds the release (default: "github" if present, else "origin")
#          --branch NAME   branch the release is made from (default: master)
#          --skip-checks   skip format check, build and tests
#          --dry-run       only show what would happen
#          --yes           do not ask before tagging and pushing
set -euo pipefail

remote="" branch="master" skip_checks=0 dry=0 yes=0 version=""
while [ $# -gt 0 ]; do
  case "$1" in
    --remote) remote="${2:?--remote needs a name}"; shift ;;
    --branch) branch="${2:?--branch needs a name}"; shift ;;
    --skip-checks) skip_checks=1 ;;
    --dry-run) dry=1 ;;
    --yes) yes=1 ;;
    -h|--help) sed -n '2,13p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    -*) echo "Unknown option: $1" >&2; exit 2 ;;
    *) version="$1" ;;
  esac
  shift
done
[ -n "$version" ] || { echo "Usage: $0 patch|minor|major|X.Y.Z [options]  (--help)" >&2; exit 2; }

cd "$(git rev-parse --show-toplevel)"
if [ -z "$remote" ]; then
  if git remote | grep -qx github; then remote=github; else remote=origin; fi
fi
git remote | grep -qx "$remote" || { echo "Remote '$remote' does not exist here (use --remote)." >&2; exit 1; }

latest="$(git tag --list 'v[0-9]*' --sort=-v:refname | grep -E '^v[0-9]+\.[0-9]+\.[0-9]+$' | head -n1 || true)"
base="${latest#v}"; base="${base:-0.0.0}"
IFS=. read -r major minor patch <<<"$base"
case "$version" in
  patch) version="$major.$minor.$((patch + 1))" ;;
  minor) version="$major.$((minor + 1)).0" ;;
  major) version="$((major + 1)).0.0" ;;
  v*) version="${version#v}" ;;
esac
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "Version must look like 1.2.3, got '$version'." >&2; exit 2; }
tag="v$version"

[ "$(git rev-parse --abbrev-ref HEAD)" = "$branch" ] || { echo "Not on branch '$branch'." >&2; exit 1; }
[ -z "$(git status --porcelain)" ] || { echo "Working tree has uncommitted changes." >&2; exit 1; }
git rev-parse -q --verify "refs/tags/$tag" >/dev/null && { echo "Tag $tag already exists." >&2; exit 1; }
git fetch -q origin "$branch"
[ "$(git rev-parse HEAD)" = "$(git rev-parse "origin/$branch")" ] \
  || { echo "HEAD differs from origin/$branch; pull or push first." >&2; exit 1; }

echo "Latest tag: ${latest:-none}  ->  new tag: $tag  (commit $(git rev-parse --short HEAD), remote: $remote)"
echo "Changes since the last tag:"
git log --oneline ${latest:+"$latest..HEAD"} | head -n 30

if [ "$skip_checks" -eq 0 ]; then
  echo "== Checks =="
  dotnet format PrintLib.slnx --verify-no-changes
  dotnet build PrintLib.slnx -c Release --nologo
  dotnet test PrintLib.slnx -c Release --no-build --nologo
  (cd web && npm ci --silent && npm run lint && npm run format:check && npm test -- --run && npm run build)
fi

if [ "$dry" -eq 1 ]; then echo "Dry run: would tag $tag and push it to '$remote'."; exit 0; fi
if [ "$yes" -eq 0 ]; then
  read -r -p "Create tag $tag and push it to '$remote'? [y/N] " answer
  [[ "$answer" =~ ^[yYjJ]$ ]] || { echo "Cancelled."; exit 1; }
fi

git tag -a "$tag" -m "Release $tag"
git push "$remote" "$tag"
echo "Pushed $tag to '$remote'. Watch the Release workflow on GitHub; the ZIP and image appear when it is done."
