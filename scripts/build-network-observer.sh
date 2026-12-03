#!/bin/zsh
set -euo pipefail
app="${1:A}"
cd "${0:A:h}/../observer"
export CGO_ENABLED=0 GOTOOLCHAIN=local GOWORK=off
# Go 1.27 raises the Darwin minimum to macOS 13. Preserve the app's macOS 12 target.
case "$(go env GOVERSION)" in
    go1.24.*|go1.25.*|go1.26.*) ;;
    *) export GOTOOLCHAIN=go1.26.11 ;;
esac
go test ./...
temp=$(mktemp -d "${TMPDIR:-/tmp}/claude-observer.XXXXXXXX")
trap 'rm -f "$temp/amd64" "$temp/arm64"; rmdir "$temp"' EXIT
for arch in amd64 arm64; do
    GOOS=darwin GOARCH=$arch go build -trimpath -ldflags '-s -w' -o "$temp/$arch" .
done
mkdir -p "$app/Contents/Helpers"
xcrun lipo -create "$temp/amd64" "$temp/arm64" -output "$app/Contents/Helpers/ClaudeNetworkObserver"
