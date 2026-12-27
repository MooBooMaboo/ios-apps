#!/usr/bin/env bash
# Builds and signs dist/linefall-quest.apk on Linux x86-64 (or WSL).
# Needs: curl, unzip, zip, a Java runtime 17+ (keytool, for apksigner). Fetches the rest from Google and Maven Central:
#   ANDROID_NDK    use this NDK (r26 or newer) instead of downloading r27c
#   ANDROID_TOOLS  use this build-tools directory instead of downloading 34.0.0
#   ANDROID_JAR    use this platform android.jar instead of downloading API 34
#   KEYSTORE       sign with this keystore (alias linefall, password in KEYPASS, default linefall)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
B="$ROOT/build/quest"; DEPS="$ROOT/build/deps"
mkdir -p "$B/obj" "$DEPS" "$ROOT/dist"
GOOGLE=https://dl.google.com/android/repository
fetch() { # url, sha1, new directory
    [[ -d "$3" ]] && return
    echo "== fetch $(basename "$1")"
    curl -fsSL --retry 3 -o "$3.zip" "$1"
    echo "$2  $3.zip" | sha1sum -c --quiet
    mkdir -p "$3.part"; unzip -q "$3.zip" -d "$3.part"; rm "$3.zip"; mv "$3.part" "$3"
}
fetch https://repo1.maven.org/maven2/org/khronos/openxr/openxr_loader_for_android/1.1.65/openxr_loader_for_android-1.1.65.aar b81c1049f63302428fbf473d1b310de51c32b969 "$DEPS/openxr" &
[[ -n "${ANDROID_NDK:-}" ]] || fetch $GOOGLE/android-ndk-r27c-linux.zip 090e8083a715fdb1a3e402d0763c388abb03fb4e "$DEPS/ndk" &
[[ -n "${ANDROID_TOOLS:-}" ]] || fetch $GOOGLE/build-tools_r34-linux.zip d6d58e0c6925a9e4d9a541e84cd1f405c2f9d2a9 "$DEPS/build-tools" &
[[ -n "${ANDROID_JAR:-}" ]] || fetch $GOOGLE/platform-34-ext7_r03.zip 1f2e9478d6a7601425ceaa553311dc43191f103d "$DEPS/platform" &
for job in $(jobs -p); do wait "$job"; done
NDK="${ANDROID_NDK:-$(echo "$DEPS"/ndk/android-ndk-*)}"
TOOLS="${ANDROID_TOOLS:-$(echo "$DEPS"/build-tools/*)}"
JAR="${ANDROID_JAR:-$(echo "$DEPS"/platform/*/android.jar)}"
BIN="$NDK/toolchains/llvm/prebuilt/linux-x86_64/bin"
CXX="$BIN/aarch64-linux-android29-clang++"; CC="$BIN/aarch64-linux-android29-clang"
GLUE="$NDK/sources/android/native_app_glue"
FL=(-O3 -march=armv8.2-a -mtune=cortex-a78 -fPIC -ffunction-sections -fdata-sections -I"$DEPS/openxr/prefab/modules/headers/include" -I"$GLUE")

echo "== compile"
OBJ=(); PIDS=()
for f in game player city audio hands gl/glrender platform/quest; do
    o="$B/obj/$(basename "$f").o"; OBJ+=("$o")
    "$CXX" -std=c++17 "${FL[@]}" -ffast-math -fno-exceptions -fno-rtti -Wall -c "$ROOT/src/$f.cpp" -o "$o" & PIDS+=($!)
done
"$CC" "${FL[@]}" -c "$GLUE/android_native_app_glue.c" -o "$B/obj/glue.o" & PIDS+=($!)
for p in "${PIDS[@]}"; do wait "$p"; done
rm -rf "$B/apk"; mkdir -p "$B/apk/lib/arm64-v8a"
"$CXX" -shared -static-libstdc++ -Wl,--gc-sections,--no-undefined,-z,max-page-size=16384,-soname,liblinefall.so -u ANativeActivity_onCreate \
    "${OBJ[@]}" "$B/obj/glue.o" -L"$DEPS/openxr/jni/arm64-v8a" -lopenxr_loader -landroid -llog -lEGL -lGLESv3 -laaudio -lm \
    -o "$B/apk/lib/arm64-v8a/liblinefall.so"
"$BIN/llvm-strip" "$B/apk/lib/arm64-v8a/liblinefall.so"
cp "$DEPS/openxr/jni/arm64-v8a/libopenxr_loader.so" "$B/apk/lib/arm64-v8a/"

echo "== package"
"$TOOLS/aapt2" compile --dir "$ROOT/quest/res" -o "$B/res.zip"
"$TOOLS/aapt2" link -I "$JAR" --manifest "$ROOT/quest/AndroidManifest.xml" -o "$B/plain.apk" "$B/res.zip"
(cd "$B/apk" && zip -q -r "$B/plain.apk" lib)
"$TOOLS/zipalign" -f -p 4 "$B/plain.apk" "$B/aligned.apk"
# Quest only installs an update signed with the same key: keep this file if you want to update in place.
KEYSTORE="${KEYSTORE:-$DEPS/linefall.keystore}"; KEYPASS="${KEYPASS:-linefall}"
[[ -f "$KEYSTORE" ]] || keytool -genkeypair -keystore "$KEYSTORE" -storepass "$KEYPASS" -keypass "$KEYPASS" -alias linefall \
    -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=LINEFALL" 2>/dev/null
"$TOOLS/apksigner" sign --ks "$KEYSTORE" --ks-pass "pass:$KEYPASS" --ks-key-alias linefall --out "$ROOT/dist/linefall-quest.apk" "$B/aligned.apk"
"$TOOLS/apksigner" verify --min-sdk-version 29 "$ROOT/dist/linefall-quest.apk"
rm -f "$ROOT/dist/linefall-quest.apk.idsig"
ls -l "$ROOT/dist/linefall-quest.apk"
echo "install: adb install -r dist/linefall-quest.apk"
