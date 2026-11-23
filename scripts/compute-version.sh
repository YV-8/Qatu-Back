#!/bin/sh
set -eu

# 1. Read the latest DEV-X.Y.Z tag (fallback to DEV-0.0.0 if none exists)
LATEST_TAG=$(git tag -l "DEV-*" --sort=-v:refname | head -n 1 || true)
if [ -z "$LATEST_TAG" ]; then
  LATEST_TAG="DEV-0.0.0"
fi

VERSION_CORE=${LATEST_TAG#DEV-}
MAJOR=$(echo "$VERSION_CORE" | cut -d. -f1)
MINOR=$(echo "$VERSION_CORE" | cut -d. -f2)
PATCH=$(echo "$VERSION_CORE" | cut -d. -f3)

# 2. Read commit message (or optional 1st argument for testing)
COMMIT_MSG=${1:-$(git log -1 --pretty=%B)}

# 3. Apply semantic bump rules
if echo "$COMMIT_MSG" | grep -qE "(BREAKING CHANGE|^[a-z]+!:|\[major\])"; then
  MAJOR=$((MAJOR + 1))
  MINOR=0
  PATCH=0
elif echo "$COMMIT_MSG" | grep -qiE "(^feat(\([^)]+\))?:|\[minor\])"; then
  MINOR=$((MINOR + 1))
  PATCH=0
else
  PATCH=$((PATCH + 1))
fi

NEW_TAG="DEV-${MAJOR}.${MINOR}.${PATCH}"
echo "Previous tag: ${LATEST_TAG}"
echo "Generated tag: ${NEW_TAG}"

# 4. Export as dotenv artifact for downstream GitLab CI jobs
echo "IMAGE_TAG=${NEW_TAG}" > build.env

