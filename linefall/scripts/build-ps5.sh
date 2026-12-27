#!/usr/bin/env bash
# Builds the PS5 app and its helper on Linux x86-64 (or WSL).
# Needs: clang/lld 18, llvm-18, zlib1g-dev, git, curl, unzip, python3.
#   PS5_PAYLOAD_SDK  use this SDK instead of downloading one
#   PS5VR_DIR        use this checkout of the packaging tools instead of cloning one
#   ULTRAPKG         path to PS5 UltraPack's ultrapkg-tool: also build an installable .pkg
#   MIRROR=1         also show the headset view on the TV (experimental)
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
B="$ROOT/build/ps5"; DEPS="$ROOT/build/deps"
mkdir -p "$B/obj" "$DEPS"
TITLE=PPSA97531
if [[ -z "${PS5_PAYLOAD_SDK:-}" ]]; then
    PS5_PAYLOAD_SDK="$DEPS/ps5-payload-sdk"
    if [[ ! -d "$PS5_PAYLOAD_SDK" ]]; then
        curl -fsSL -o "$DEPS/sdk.zip" https://github.com/ps5-payload-dev/sdk/releases/latest/download/ps5-payload-sdk.zip
        unzip -q "$DEPS/sdk.zip" -d "$DEPS"
    fi
fi
export PS5_PAYLOAD_SDK
# The app converter, start-up code and clean-room libc come from PS5VR (GPL-3.0), at a fixed commit.
if [[ -z "${PS5VR_DIR:-}" ]]; then
    PS5VR_DIR="$DEPS/ps5vr"
    [[ -d "$PS5VR_DIR/.git" ]] || GIT_LFS_SKIP_SMUDGE=1 git clone -q https://github.com/killua-zhul/psvr2-player "$PS5VR_DIR"
    git -C "$PS5VR_DIR" checkout -q 39cfc7baea065639c05eddd45171583e25d0e889
fi
KIT="$PS5VR_DIR/app/tools/native-app"
CC="$PS5_PAYLOAD_SDK/bin/prospero-clang"; CXX="$PS5_PAYLOAD_SDK/bin/prospero-clang++"
LIB="$PS5_PAYLOAD_SDK/target/lib"
FL=(-O3 -march=znver2 -fno-plt -fno-stack-protector -ffunction-sections -fdata-sections)

echo "== converter"
[[ -x "$B/ps5-native-tool" ]] || clang++ -std=c++20 -O2 -w "$KIT"/{native_app_builder,self_container,elf_object,sce_module_writer}.cpp -lz -o "$B/ps5-native-tool"

echo "== compile"
OBJ=()
for f in game player city render audio hands platform/ps5; do
    o="$B/obj/$(basename "$f").o"
    "$CXX" -std=c++17 "${FL[@]}" -ffast-math -fno-exceptions -fno-rtti -Wall -DLF_MIRROR="${MIRROR:-0}" -c "$ROOT/src/$f.cpp" -o "$o"
    OBJ+=("$o")
done
"$CXX" -std=c++20 -O2 -fno-exceptions -fno-rtti "${FL[@]:2}" -c "$KIT/app_crt.cpp" -o "$B/obj/crt.o"
"$CXX" -std=c++20 -O2 -fno-exceptions -fno-rtti "${FL[@]:2}" -c "$KIT/app_cpp_runtime.cpp" -o "$B/obj/cxxrt.o"
"$CC" -std=gnu11 -O2 -w "${FL[@]:2}" -c "$KIT/stubs/libc_ext.c" -o "$B/obj/libc_ext.o"
"$CC" -std=gnu11 -O2 -w "${FL[@]:2}" -c "$PS5VR_DIR/app/runtime/malloc_shim.c" -o "$B/obj/malloc.o"
"$PS5_PAYLOAD_SDK/bin/prospero-ar" rcs "$B/obj/libpthread.a" "$B/obj/cxxrt.o"

echo "== link"
"$PS5_PAYLOAD_SDK/bin/prospero-lld" -T "$KIT/ps5-pie.ld" --eh-frame-hdr --gc-sections --allow-multiple-definition \
    --version-script "$KIT/app-symbols.map" --exclude-libs=ALL -L "$B/obj" -e _start -o "$B/pie.elf" \
    "$B/obj/malloc.o" "$B/obj/crt.o" "$B/obj/cxxrt.o" "$B/obj/libc_ext.o" "${OBJ[@]}" \
    "$LIB/libc++.a" "$LIB/libc++abi.a" "$LIB/libunwind.a" --as-needed "$LIB"/*.so --start-group "$LIB/libc.a" --end-group

echo "== package"
"$B/ps5-native-tool" link --in "$B/pie.elf" --out "$B/eboot.elf" --stub-dir "$LIB" \
    --module-sdk 0x02000009 --companion-sdk 0x08050001 --file-name eboot.elf
APP="$ROOT/dist/$TITLE"
rm -rf "$APP"; mkdir -p "$APP/sce_sys" "$APP/sce_module"
"$B/ps5-native-tool" self --sign --in "$B/eboot.elf" --out "$APP/eboot.bin" --magic 0x1D3D154F
"$B/ps5-native-tool" self --inspect --file "$APP/eboot.bin"
cp "$KIT/runtime/libc.prx" "$APP/sce_module/"
cp "$ROOT"/sce_sys/* "$APP/sce_sys/"
"$CC" -O2 -Wall -o "$ROOT/dist/linefall-helper.elf" "$ROOT/helper/linefall-helper.c" -lkernel_sys
if [[ -n "${ULTRAPKG:-}" ]]; then
    echo "== pkg"
    # A package wants the PS5 container magic; the folder build keeps the other one.
    PSRC="$ROOT/build/pkg-src/$TITLE"
    rm -rf "$ROOT/build/pkg-src" "$ROOT"/dist/*.pkg; mkdir -p "$PSRC"
    cp -r "$APP/." "$PSRC/"
    "$B/ps5-native-tool" self --sign --in "$B/eboot.elf" --out "$PSRC/eboot.bin" --magic 0xEEF51454
    "$ULTRAPKG" build "$PSRC" "$ROOT/dist" --content-id "UP9000-${TITLE}_00-LINEFALL00000000" --title-id "$TITLE" \
        --title LINEFALL --version 01.000.000 --level 4 > "$ROOT/build/pkg.log" 2>&1 || { tail -20 "$ROOT/build/pkg.log"; exit 1; }
    "$ULTRAPKG" validate "$ROOT"/dist/*.pkg | tail -1
fi
echo "== done"; find "$ROOT/dist" -type f -printf '%10s  %P\n'
