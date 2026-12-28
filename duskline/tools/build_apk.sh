#!/usr/bin/env bash
# Builds build/duskline.apk from a clean checkout.
#
# Needs on your machine:
#   Godot 4.7.1        as "godot" on PATH, or GODOT=/path/to/godot
#   Android SDK        ANDROID_HOME set, with platform-tools, platforms;android-36, build-tools;36.1.0,
#                      ndk;29.0.14206865 and cmake;3.10.2.4988404
#   Java 17 or newer   JAVA_HOME set
set -euo pipefail
cd "$(dirname "$0")/.."
GODOT=${GODOT:-godot}
VERSION=4.7.1
PLUGIN=5.2.0
: "${ANDROID_HOME:?set ANDROID_HOME to your Android SDK}" "${JAVA_HOME:?set JAVA_HOME to a JDK 17 or newer}"

case "$(uname)" in
  Darwin) data="$HOME/Library/Application Support/Godot"; conf="$data" ;;
  *) data="${XDG_DATA_HOME:-$HOME/.local/share}/godot"; conf="${XDG_CONFIG_HOME:-$HOME/.config}/godot" ;;
esac
templates="$data/export_templates/$VERSION.stable"

if [ ! -f "$templates/android_source.zip" ]; then
  echo "Fetching Godot $VERSION export templates (about 1 GB, once)"
  tmp=$(mktemp -d)
  curl -fL -o "$tmp/t.tpz" "https://github.com/godotengine/godot/releases/download/$VERSION-stable/Godot_v$VERSION-stable_export_templates.tpz"
  unzip -q "$tmp/t.tpz" -d "$tmp"; mkdir -p "$templates"; mv "$tmp"/templates/* "$templates/"; rm -rf "$tmp"
fi
if [ ! -d addons/godotopenxrvendors ]; then
  echo "Fetching the OpenXR vendors plugin $PLUGIN"
  tmp=$(mktemp -d)
  curl -fL -o "$tmp/v.zip" "https://github.com/GodotVR/godot_openxr_vendors/releases/download/$PLUGIN-stable/godotopenxrvendorsaddon.zip"
  unzip -q "$tmp/v.zip" -d "$tmp"; mkdir -p addons; cp -R "$(find "$tmp" -type d -path '*addons/godotopenxrvendors' | head -1)" addons/; rm -rf "$tmp"
fi

mkdir -p build
key="$PWD/build/duskline.keystore"          # your own key; keep it, updates must be signed with the same one
[ -f "$key" ] || "$JAVA_HOME/bin/keytool" -genkeypair -keystore "$key" -alias duskline -storepass duskline -keypass duskline -keyalg RSA -validity 10000 -dname "CN=Duskline"
export GODOT_ANDROID_KEYSTORE_RELEASE_PATH="$key" GODOT_ANDROID_KEYSTORE_RELEASE_USER=duskline GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD=duskline

settings="$conf/editor_settings-4.7.tres"
if ! grep -qs "export/android/android_sdk_path" "$settings"; then
  mkdir -p "$conf"
  [ -f "$settings" ] || printf '[gd_resource type="EditorSettings" format=3]\n\n[resource]\n' > "$settings"
  printf 'export/android/android_sdk_path = "%s"\nexport/android/java_sdk_path = "%s"\n' "$ANDROID_HOME" "$JAVA_HOME" >> "$settings"
fi

"$GODOT" --headless --import
"$GODOT" --headless --install-android-build-template --export-release Quest build/duskline.apk
"$ANDROID_HOME"/build-tools/36.1.0/apksigner verify build/duskline.apk
ls -lh build/duskline.apk
echo "Install:  adb install -r build/duskline.apk"
