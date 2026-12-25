#!/usr/bin/env bash
set -euo pipefail

PUBLISH_DIR=""
OUTPUT_DIR=""
ARCH=""
VERSION=""
DMG_NAME=""

while [[ $# -gt 0 ]]; do
  case "$1" in
    --publish-dir)
      PUBLISH_DIR="$2"
      shift 2
      ;;
    --output-dir)
      OUTPUT_DIR="$2"
      shift 2
      ;;
    --arch)
      ARCH="$2"
      shift 2
      ;;
    --version)
      VERSION="$2"
      shift 2
      ;;
    --dmg-name)
      DMG_NAME="$2"
      shift 2
      ;;
    *)
      echo "Unknown option: $1" >&2
      exit 1
      ;;
  esac
done

if [[ -z "$PUBLISH_DIR" || -z "$OUTPUT_DIR" || -z "$ARCH" ]]; then
  echo "Usage: $0 --publish-dir <dir> --output-dir <dir> --arch <arm64|x64> [--version <ver>] [--dmg-name <file.dmg>]" >&2
  exit 1
fi

if [[ "$ARCH" != "arm64" && "$ARCH" != "x64" ]]; then
  echo "Unsupported arch: $ARCH (expected arm64 or x64)" >&2
  exit 1
fi

if [[ ! -d "$PUBLISH_DIR" ]]; then
  echo "Publish directory does not exist: $PUBLISH_DIR" >&2
  exit 1
fi

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"

if [[ -z "$VERSION" ]]; then
  VERSION="$(python3 -c "import xml.etree.ElementTree as ET; print(ET.parse('$REPO_ROOT/Directory.Build.props').findtext('./PropertyGroup/Version').strip())")"
fi

if [[ ! "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?$ ]]; then
  echo "Invalid version format: $VERSION" >&2
  exit 1
fi

if [[ -z "$DMG_NAME" ]]; then
  DMG_NAME="TimeKeeper-${VERSION}-macos-${ARCH}.dmg"
fi

mkdir -p "$OUTPUT_DIR"
OUTPUT_DIR="$(cd "$OUTPUT_DIR" && pwd)"
DMG_PATH="${OUTPUT_DIR}/${DMG_NAME}"

WORK_DIR="$(mktemp -d "${TMPDIR:-/tmp}/tk-dmg-XXXXXX")"
cleanup() {
  rm -rf "$WORK_DIR"
}
trap cleanup EXIT

APP_DIR="${WORK_DIR}/stage/TimeKeeper.app"
CONTENTS_DIR="${APP_DIR}/Contents"
MACOS_DIR="${CONTENTS_DIR}/MacOS"
RESOURCES_DIR="${CONTENTS_DIR}/Resources"

mkdir -p "$MACOS_DIR" "$RESOURCES_DIR"
cp -R "${PUBLISH_DIR}/." "$MACOS_DIR/"
chmod +x "${MACOS_DIR}/TimeKeeper"

# Generate iconset and compile AppIcon.icns
ICON_WORK="${WORK_DIR}/icons"
python3 "${REPO_ROOT}/tools/generate_icons.py" --target macos --output "$ICON_WORK"
iconutil -c icns "${ICON_WORK}/TimeKeeper.iconset" -o "${RESOURCES_DIR}/AppIcon.icns"

# Render Info.plist from template
python3 - "$SCRIPT_DIR/Info.plist.template" "${CONTENTS_DIR}/Info.plist" "$VERSION" <<'PY'
import sys
import xml.sax.saxutils as saxutils

template_path, out_path, version = sys.argv[1], sys.argv[2], sys.argv[3]
content = open(template_path, "r", encoding="utf-8").read()
escaped = saxutils.escape(version)
content = content.replace("{{SHORT_VERSION}}", escaped).replace("{{BUNDLE_VERSION}}", escaped)
with open(out_path, "w", encoding="utf-8") as f:
    f.write(content)
PY

# Ad-hoc code signing so the app can launch on Apple Silicon / Gatekeeper
# (not Developer ID signing or notarization; first launch may still need right-click > Open)
codesign --force --deep --sign - "$APP_DIR"
codesign --verify --deep --strict "$APP_DIR"

# Add /Applications symlink for drag-and-drop installation
ln -s /Applications "${WORK_DIR}/stage/Applications"

rm -f "$DMG_PATH"
hdiutil create \
  -volname "タイムキーパー" \
  -srcfolder "${WORK_DIR}/stage" \
  -ov \
  -format UDZO \
  "$DMG_PATH"

echo "NOTE: macOS app is ad-hoc signed only; NOT Developer ID signed or notarized."
echo "Created DMG: $DMG_PATH"
