#!/usr/bin/env bash
# Creates the fork: upstream Fusion at a fixed commit, plus the patches in this folder.
# Usage: ./setup.sh [target directory]
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
target="${1:-$here/BONELAB-Fusion}"
base="b291837249ad2b7d98fe9b68fcdc44951072c032" # upstream develop, 1.15.0

if [ -e "$target" ]; then
    echo "$target already exists. Choose another directory." >&2
    exit 1
fi

git init -q "$target"
cd "$target"
git config core.autocrlf false
git remote add upstream https://github.com/Lakatrazz/BONELAB-Fusion.git

echo "Downloading upstream Fusion (about 400 MB)..."
git fetch -q --depth 1 upstream "$base"
git checkout -q -b epic-crossplay FETCH_HEAD

git -c user.name="Fusion Epic" -c user.email="fusion-epic@localhost" am -q --keep-cr "$here"/patches/*.patch

echo "Fork created in $target"
