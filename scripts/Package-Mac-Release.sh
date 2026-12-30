#!/bin/bash

set -euo pipefail

# Physical paths: a symlinked checkout changes the embedded resource names.
script_directory="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -P)"
repository_root="$(cd "$script_directory/.." && pwd -P)"

version="2.3.0"
rid=""
output_directory="$repository_root/dist"
scrcpy_archive=""
skip_tests=0
include_app=0

scrcpy_version="5.0.1"
dotnet_runtime_version="8.0.30"
dotnet_license_url="https://raw.githubusercontent.com/dotnet/runtime/v8.0.30/LICENSE.TXT"
dotnet_license_sha256="cfc21f5e8bd655ae997eec916138b707b1d290b83272c02a95c9f821b8c87310"
dotnet_notices_url="https://raw.githubusercontent.com/dotnet/runtime/v8.0.30/THIRD-PARTY-NOTICES.TXT"
dotnet_notices_sha256="97c1a7b3da6a4c6ad516448719f45114b41a4d4c5aa300a944476e2e4f5da438"

usage() {
    cat <<'EOF'
Create one prebuilt, self-contained DX Manager portable ZIP for macOS.

Usage:
  scripts/Package-Mac-Release.sh --rid osx-arm64|osx-x64 [options]

Options:
  --version VERSION          Package version (default: 2.3.0)
  --output-dir DIRECTORY    Generated ZIP directory (default: ./dist)
  --scrcpy-archive FILE     Use an already downloaded official scrcpy archive
  --skip-tests              Skip the test suites (intended only after CI tests)
  --include-app             Also include a Finder-launchable DX Manager.app
                            and create a DMG with the same app
  -h, --help                Show this help

Signing (environment variables; all optional):
  DXM_CODESIGN_IDENTITY     "Developer ID Application: …" identity in the
                            keychain. Default "-" (ad-hoc, not notarizable).
  DXM_CODESIGN_KEYCHAIN     Keychain that holds that identity.
  DXM_HARDENED_RUNTIME=1    Use the hardened runtime even for ad-hoc builds
                            (always on with a Developer ID identity).
  DXM_NOTARY_KEY_PATH, DXM_NOTARY_KEY_ID, DXM_NOTARY_ISSUER
                            App Store Connect API key (.p8) used to notarize
                            the whole package and staple DX Manager.app.
                            Requires a Developer ID identity.

Examples:
  scripts/Package-Mac-Release.sh --rid osx-arm64
  scripts/Package-Mac-Release.sh --rid osx-x64 --version 2.3.0
EOF
}

fail() {
    echo "Package-Mac-Release: $*" >&2
    exit 1
}

require_command() {
    command -v "$1" >/dev/null 2>&1 || fail "required command not found: $1"
}

sha256_file() {
    shasum -a 256 "$1" | awk '{print $1}'
}

verify_sha256() {
    local file_path="$1"
    local expected="$2"
    local description="$3"
    local actual
    actual="$(sha256_file "$file_path")"
    [[ "$actual" == "$expected" ]] ||
        fail "$description SHA-256 mismatch: expected $expected, got $actual"
}

download_verified() {
    local url="$1"
    local destination="$2"
    local expected="$3"
    local description="$4"
    curl --fail --location --retry 3 --silent --show-error \
        "$url" --output "$destination"
    verify_sha256 "$destination" "$expected" "$description"
}

assert_architecture() {
    local binary="$1"
    local expected="$2"
    local description="$3"
    local architectures
    architectures="$(lipo -archs "$binary" 2>/dev/null || true)"
    case " $architectures " in
        *" $expected "*) ;;
        *) fail "$description architecture is '$architectures', expected '$expected': $binary" ;;
    esac
}

assert_portable_dependencies() {
    local binary="$1"
    local dependencies
    dependencies="$(otool -L "$binary" | grep '^[[:space:]]' || true)"
    if printf '%s\n' "$dependencies" | grep -E '/opt/homebrew|/usr/local|/Users/|/private/tmp|/var/folders/' >/dev/null; then
        fail "build-machine dependency found in $binary:\n$dependencies"
    fi
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --rid)
            [[ $# -ge 2 ]] || fail "--rid requires a value"
            rid="$2"
            shift 2
            ;;
        --version)
            [[ $# -ge 2 ]] || fail "--version requires a value"
            version="$2"
            shift 2
            ;;
        --output-dir)
            [[ $# -ge 2 ]] || fail "--output-dir requires a value"
            output_directory="$2"
            shift 2
            ;;
        --scrcpy-archive)
            [[ $# -ge 2 ]] || fail "--scrcpy-archive requires a value"
            scrcpy_archive="$2"
            shift 2
            ;;
        --skip-tests)
            skip_tests=1
            shift
            ;;
        --include-app)
            include_app=1
            shift
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        *)
            fail "unknown argument: $1"
            ;;
    esac
done

[[ "$(uname -s)" == "Darwin" ]] || fail "this packaging script must run on macOS"
[[ -n "$rid" ]] || fail "--rid is required"
[[ "$version" =~ ^[0-9A-Za-z][0-9A-Za-z._-]*$ ]] ||
    fail "version contains unsupported filename characters: $version"
bundle_version="${version%%-*}"
if [[ $include_app -eq 1 ]]; then
    [[ "$bundle_version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] ||
        fail "--include-app requires a major.minor.patch version (optional -prerelease suffix)"
fi

case "$rid" in
    osx-arm64)
        package_arch="arm64"
        binary_arch="arm64"
        scrcpy_asset_arch="aarch64"
        scrcpy_sha256="33611e51977a8289e2e124b220f727895181ef2eb9060e0987a4dc2db9cf0d6b"
        ;;
    osx-x64)
        package_arch="x64"
        binary_arch="x86_64"
        scrcpy_asset_arch="x86_64"
        scrcpy_sha256="31a5467a9e907f162b093267cbbab1276b15c6e709c2ea8159566a8d165beb50"
        ;;
    *)
        fail "unsupported RID '$rid'; use osx-arm64 or osx-x64"
        ;;
esac

require_command dotnet
require_command curl
require_command shasum
require_command tar
require_command lipo
require_command otool
require_command codesign
require_command ditto
require_command unzip
require_command zip
require_command date
require_command sed
require_command plutil
if [[ $include_app -eq 1 ]]; then
    require_command clang
    require_command hdiutil
fi

sign_identity="${DXM_CODESIGN_IDENTITY:--}"
[[ -n "$sign_identity" ]] || sign_identity="-"
sign_keychain=()
if [[ -n "${DXM_CODESIGN_KEYCHAIN:-}" ]]; then
    sign_keychain=(--keychain "$DXM_CODESIGN_KEYCHAIN")
fi
entitlements="$repository_root/build/macos/DXManager.entitlements"
hardened=0
if [[ "$sign_identity" != "-" || "${DXM_HARDENED_RUNTIME:-0}" == "1" ]]; then
    hardened=1
fi
notarize=0
if [[ -n "${DXM_NOTARY_KEY_PATH:-}${DXM_NOTARY_KEY_ID:-}${DXM_NOTARY_ISSUER:-}" ]]; then
    [[ -f "${DXM_NOTARY_KEY_PATH:-}" && -n "${DXM_NOTARY_KEY_ID:-}" && -n "${DXM_NOTARY_ISSUER:-}" ]] ||
        fail "notarization needs DXM_NOTARY_KEY_PATH, DXM_NOTARY_KEY_ID and DXM_NOTARY_ISSUER"
    [[ "$sign_identity" != "-" ]] ||
        fail "notarization requires a Developer ID identity in DXM_CODESIGN_IDENTITY"
    require_command xcrun
    notarize=1
fi

# sign_code FILE [entitlements]: Developer ID builds get the hardened runtime
# and a secure timestamp, both required by Apple notarization.
sign_code() {
    local target="$1"
    local with_entitlements="${2:-}"
    local options=(--force --sign "$sign_identity")
    if [[ ${#sign_keychain[@]} -gt 0 ]]; then
        options+=("${sign_keychain[@]}")
    fi
    if [[ "$sign_identity" == "-" ]]; then
        options+=(--timestamp=none)
    else
        options+=(--timestamp)
    fi
    if [[ $hardened -eq 1 ]]; then
        options+=(--options runtime)
        if [[ -n "$with_entitlements" ]]; then
            options+=(--entitlements "$entitlements")
        fi
    fi
    codesign "${options[@]}" "$target"
}

output_directory="$(mkdir -p "$output_directory" && cd "$output_directory" && pwd)"
temporary_base="${TMPDIR:-/tmp}"
temporary_base="${temporary_base%/}"
work_root="$(mktemp -d "$temporary_base/dx-manager-macos-package.XXXXXX")"
output_staging=""

source_date_epoch="${SOURCE_DATE_EPOCH:-}"
if [[ -z "$source_date_epoch" ]] && command -v git >/dev/null 2>&1; then
    source_date_epoch="$(git -C "$repository_root" log -1 --format=%ct 2>/dev/null || true)"
fi
if [[ -z "$source_date_epoch" ]]; then
    source_date_epoch="946684800"
fi
[[ "$source_date_epoch" =~ ^[0-9]+$ ]] ||
    fail "SOURCE_DATE_EPOCH must contain Unix epoch seconds: $source_date_epoch"
normalized_timestamp="$(date -u -r "$source_date_epoch" +%Y%m%d%H%M.%S)"

dmg_mount=""
cleanup() {
    [[ -z "$dmg_mount" ]] || hdiutil detach "$dmg_mount" -force -quiet || true
    case "$work_root" in
        "$temporary_base"/dx-manager-macos-package.*)
            rm -rf -- "$work_root"
            ;;
    esac
    case "${output_staging:-}" in
        "$output_directory"/.dx-manager-macos-output.*)
            rm -rf -- "$output_staging"
            ;;
    esac
}
trap cleanup EXIT
output_staging="$(mktemp -d "$output_directory/.dx-manager-macos-output.XXXXXX")"

if [[ $skip_tests -eq 0 ]]; then
    "$repository_root/scripts/Test-MacDesktopControls.sh"
    dotnet test "$repository_root/DexManager.Tests/DexManager.Tests.csproj" \
        --configuration Release --nologo
    dotnet run --project "$repository_root/DexManager.MultiDeviceTests/DexManager.MultiDeviceTests.csproj" \
        --configuration Release
    dotnet run --project "$repository_root/DexManager.ServiceTests/DexManager.ServiceTests.csproj" \
        --configuration Release
fi

main_publish="$work_root/publish-main"
proxy_publish="$work_root/publish-proxy"

dotnet publish "$repository_root/DexManager.Mac/DexManager.Mac.csproj" \
    --configuration Release \
    --framework net8.0 \
    --runtime "$rid" \
    --self-contained true \
    --output "$main_publish" \
    -p:Version="$version" \
    -p:RuntimeFrameworkVersion="$dotnet_runtime_version" \
    -p:TreatWarningsAsErrors=true \
    -p:CopyBundledMacTools=false \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=false \
    -p:PublishTrimmed=false \
    -p:DebugSymbols=false \
    -p:DebugType=None

dotnet publish "$repository_root/DexManager.AdbProxy/DexManager.AdbProxy.csproj" \
    --configuration Release \
    --framework net8.0 \
    --runtime "$rid" \
    --self-contained true \
    --output "$proxy_publish" \
    -p:Version="$version" \
    -p:RuntimeFrameworkVersion="$dotnet_runtime_version" \
    -p:TreatWarningsAsErrors=true \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=false \
    -p:PublishTrimmed=false \
    -p:DebugSymbols=false \
    -p:DebugType=None

[[ -f "$main_publish/DXManager.Mac" ]] || fail "DXManager.Mac publish output is missing"
[[ -f "$proxy_publish/DXMAdbProxy" ]] || fail "DXMAdbProxy publish output is missing"
for resource in DexManager.Resources.Strings.resources DexManager.Resources.Strings.ko.resources; do
    LC_ALL=C grep -aqF "$resource" "$main_publish/DXManager.Mac" || fail "missing embedded text: $resource"
done

scrcpy_archive_name="scrcpy-macos-$scrcpy_asset_arch-v$scrcpy_version.tar.gz"
scrcpy_download="$work_root/$scrcpy_archive_name"
if [[ -n "$scrcpy_archive" ]]; then
    [[ -f "$scrcpy_archive" ]] || fail "scrcpy archive not found: $scrcpy_archive"
    cp "$scrcpy_archive" "$scrcpy_download"
    verify_sha256 "$scrcpy_download" "$scrcpy_sha256" "scrcpy $scrcpy_version $package_arch archive"
else
    scrcpy_url="https://github.com/Genymobile/scrcpy/releases/download/v$scrcpy_version/$scrcpy_archive_name"
    download_verified "$scrcpy_url" "$scrcpy_download" "$scrcpy_sha256" \
        "scrcpy $scrcpy_version $package_arch archive"
fi

scrcpy_extract="$work_root/scrcpy"
mkdir -p "$scrcpy_extract"
tar -xzf "$scrcpy_download" -C "$scrcpy_extract"
scrcpy_root="$scrcpy_extract/scrcpy-macos-$scrcpy_asset_arch-v$scrcpy_version"
[[ -d "$scrcpy_root" ]] || fail "official scrcpy archive has an unexpected directory layout"
for required in scrcpy scrcpy-server adb LICENSE; do
    [[ -f "$scrcpy_root/$required" ]] || fail "official scrcpy archive is missing: $required"
done

package_parent="$work_root/package"
package_root="$package_parent/DX Manager"
mkdir -p "$package_root/tools/scrcpy" "$package_root/tools/adb-proxy" \
    "$package_root/tools/loopback" "$package_root/tools/companion" \
    "$package_root/config" "$package_root/licenses" "$package_root/docs"

cp "$main_publish/DXManager.Mac" "$package_root/DXManager.Mac"
cp "$proxy_publish/DXMAdbProxy" "$package_root/tools/adb-proxy/DXMAdbProxy"
cp -R "$scrcpy_root/." "$package_root/tools/scrcpy/"
# Hidden-preview DeX helper: Android dex payload, verified against its pin.
(
    cd "$repository_root/tools/loopback"
    shasum -a 256 -c dxm-loopback.jar.sha256 >/dev/null
) || fail "tools/loopback/dxm-loopback.jar does not match its SHA-256 pin"
for loopback_file in dxm-loopback.jar dxm-loopback.jar.sha256 LICENSE NOTICE; do
    cp "$repository_root/tools/loopback/$loopback_file" "$package_root/tools/loopback/"
done
cp "$repository_root/tools/loopback/LICENSE" "$package_root/licenses/dxm-loopback-LICENSE.txt"
cp "$repository_root/tools/loopback/NOTICE" "$package_root/licenses/dxm-loopback-NOTICE.txt"
# Official signed Companion. The app installs it only when the user chooses to.
companion_root="$repository_root/companion"
companion_apk="$companion_root/$(plutil -extract ApkRelativePath raw -o - "$companion_root/release.json")"
companion_sha256="$(plutil -extract ApkSha256 raw -o - "$companion_root/release.json" | tr 'A-F' 'a-f')"
[[ -f "$companion_apk" ]] || fail "the signed DX Companion APK is missing: $companion_apk"
verify_sha256 "$companion_apk" "$companion_sha256" "DX Companion APK"
grep -qi "ApkSha256 = \"$companion_sha256\"" "$companion_root/integration/CompanionRelease.cs" ||
    fail "the app's Companion constants do not match companion/release.json"
cp "$companion_apk" "$package_root/tools/companion/DX-Companion.apk"
cp "$companion_root/licenses/Pretendard-LICENSE.txt" "$package_root/tools/companion/"
cp "$companion_root/licenses/Pretendard-LICENSE.txt" "$package_root/licenses/"
cp "$repository_root/build/macos/Start DX Manager.command" \
    "$package_root/Start DX Manager.command"
cp "$repository_root/build/macos/PORTABLE_PACKAGE.txt" \
    "$package_root/PORTABLE_PACKAGE.txt"
sed "s/<version>/$version/g" \
    "$repository_root/docs/PACKAGE_README_MACOS.md" > "$package_root/README.md"
sed "s/<version>/$version/g" \
    "$repository_root/docs/MACOS_GUIDE.md" > "$package_root/docs/MACOS_GUIDE.md"
cp "$repository_root/docs/MACOS_GUI_PARITY.md" "$package_root/docs/"
cp "$repository_root/DexManager/config/README.txt" "$package_root/config/README.txt"
cp "$repository_root/LICENSE" "$package_root/LICENSE"
cp "$repository_root/DexManager/licenses/THIRD_PARTY_NOTICES_MACOS.md" \
    "$package_root/licenses/THIRD_PARTY_NOTICES.md"
cp "$repository_root/DexManager/licenses/scrcpy-LICENSE.txt" "$package_root/licenses/"
cp "$repository_root/DexManager/licenses/LGPL-2.1-LICENSE.txt" "$package_root/licenses/"
cp "$repository_root/DexManager/licenses/SDL3-LICENSE.txt" "$package_root/licenses/"
cp "$repository_root/DexManager/licenses/zlib-LICENSE.txt" "$package_root/licenses/"
cp "$repository_root/DexManager/licenses/dav1d-LICENSE.txt" "$package_root/licenses/"

dotnet_license="$work_root/dotnet-LICENSE.txt"
dotnet_notices="$work_root/dotnet-THIRD-PARTY-NOTICES.txt"
download_verified "$dotnet_license_url" "$dotnet_license" \
    "$dotnet_license_sha256" ".NET Runtime $dotnet_runtime_version license"
download_verified "$dotnet_notices_url" "$dotnet_notices" \
    "$dotnet_notices_sha256" ".NET Runtime $dotnet_runtime_version third-party notices"
cp "$dotnet_license" "$package_root/licenses/dotnet-LICENSE.txt"
cp "$dotnet_notices" "$package_root/licenses/dotnet-THIRD-PARTY-NOTICES.txt"

find "$package_root" -type d -exec chmod 755 {} +
find "$package_root" -type f -exec chmod 644 {} +
chmod 755 "$package_root/DXManager.Mac" \
    "$package_root/Start DX Manager.command" \
    "$package_root/tools/adb-proxy/DXMAdbProxy" \
    "$package_root/tools/scrcpy/scrcpy" \
    "$package_root/tools/scrcpy/adb"

for required in \
    "DXManager.Mac" \
    "Start DX Manager.command" \
    "PORTABLE_PACKAGE.txt" \
    "README.md" \
    "LICENSE" \
    "tools/adb-proxy/DXMAdbProxy" \
    "tools/scrcpy/scrcpy" \
    "tools/scrcpy/scrcpy-server" \
    "tools/scrcpy/adb" \
    "tools/loopback/dxm-loopback.jar" \
    "tools/loopback/NOTICE" \
    "tools/companion/DX-Companion.apk" \
    "licenses/Pretendard-LICENSE.txt" \
    "licenses/THIRD_PARTY_NOTICES.md" \
    "licenses/dotnet-LICENSE.txt" \
    "licenses/dotnet-THIRD-PARTY-NOTICES.txt"; do
    [[ -f "$package_root/$required" ]] || fail "required package file is missing: $required"
done

if grep -F '<version>' "$package_root/README.md" \
    "$package_root/docs/MACOS_GUIDE.md" >/dev/null; then
    fail "package documentation still contains an unresolved version placeholder"
fi

unexpected="$(find "$package_root" \
    \( -name 'settings.json*' -o -name '*.pdb' -o -name '*.dSYM' \
       -o -name '.DS_Store' -o -name '*.keystore' -o -name 'signing.properties' \
       -o -name '*.cs' -o -name '*.csproj' -o -name '*.sln' \) \
    -print -quit)"
[[ -z "$unexpected" ]] || fail "private, source, or debug file found in package: $unexpected"

symlink="$(find "$package_root" -type l -print -quit)"
[[ -z "$symlink" ]] || fail "symbolic links are not allowed in the portable package: $symlink"

assert_architecture "$package_root/DXManager.Mac" "$binary_arch" "DX Manager"
assert_architecture "$package_root/tools/adb-proxy/DXMAdbProxy" "$binary_arch" "ADB proxy"
assert_architecture "$package_root/tools/scrcpy/scrcpy" "$binary_arch" "scrcpy"
assert_architecture "$package_root/tools/scrcpy/adb" "$binary_arch" "ADB"

assert_portable_dependencies "$package_root/DXManager.Mac"
assert_portable_dependencies "$package_root/tools/adb-proxy/DXMAdbProxy"
assert_portable_dependencies "$package_root/tools/scrcpy/scrcpy"
assert_portable_dependencies "$package_root/tools/scrcpy/adb"

for signed_binary in \
    "$package_root/DXManager.Mac" \
    "$package_root/tools/adb-proxy/DXMAdbProxy"; do
    sign_code "$signed_binary" entitlements
    codesign --verify --strict "$signed_binary"
done

for upstream_binary in \
    "$package_root/tools/scrcpy/scrcpy" \
    "$package_root/tools/scrcpy/adb"; do
    # Notarization requires every executable under this Developer ID.
    if [[ "$sign_identity" != "-" ]] ||
        ! codesign --verify --strict "$upstream_binary" 2>/dev/null; then
        sign_code "$upstream_binary"
    fi
    codesign --verify --strict "$upstream_binary"
done

host_arch="$(uname -m)"
if [[ "${CI:-}" == "true" && "$host_arch" != "$binary_arch" ]]; then
    fail "CI runner architecture is $host_arch, expected $binary_arch for $rid"
fi
if [[ "$host_arch" == "$binary_arch" ]]; then
    clean_path="/usr/bin:/bin:/usr/sbin:/sbin"

    version_output="$(PATH="$clean_path" \
        "$package_root/DXManager.Mac" --version)"
    [[ "$version_output" == *"$version"* ]] ||
        fail "DX Manager version output does not contain $version: $version_output"
    PATH="$clean_path" "$package_root/DXManager.Mac" --help >/dev/null
    proxy_output="$(PATH="$clean_path" \
        "$package_root/tools/adb-proxy/DXMAdbProxy" --self-test)"
    [[ "$proxy_output" == *"$version"* ]] ||
        fail "ADB proxy self-test output does not contain $version: $proxy_output"
    scrcpy_output="$(PATH="$clean_path" \
        "$package_root/tools/scrcpy/scrcpy" --version 2>&1)"
    [[ "$scrcpy_output" == *"scrcpy $scrcpy_version"* ]] ||
        fail "scrcpy version verification failed: $scrcpy_output"
    PATH="$clean_path" \
        "$package_root/tools/scrcpy/adb" version >/dev/null
else
    echo "Skipping executable smoke tests: host is $host_arch, package is $binary_arch."
    echo "The matching GitHub Actions runner performs these tests before artifact upload."
fi

if [[ $include_app -eq 1 ]]; then
    # Reuse the already verified portable payload, not a second publish pipeline.
    app_root="$work_root/app/DX Manager.app"
    app_macos="$app_root/Contents/MacOS"
    app_resources="$app_root/Contents/Resources"
    mkdir -p "$app_macos/tools/scrcpy" "$app_macos/tools/adb-proxy" "$app_resources"
    cp "$package_root/DXManager.Mac" "$app_macos/"
    cp "$package_root/tools/adb-proxy/DXMAdbProxy" "$app_macos/tools/adb-proxy/"
    cp "$package_root/tools/scrcpy/scrcpy" "$package_root/tools/scrcpy/adb" "$app_macos/tools/scrcpy/"
    cp "$package_root/PORTABLE_PACKAGE.txt" "$app_resources/"
    # scrcpy-server is a Java payload, not macOS executable code. Keep it and
    # other tool data in Resources so signing does not treat them as helpers.
    cp -R "$package_root/tools" "$app_resources/"
    rm "$app_resources/tools/adb-proxy/DXMAdbProxy" \
        "$app_resources/tools/scrcpy/scrcpy" "$app_resources/tools/scrcpy/adb"
    cp -R "$package_root/licenses" "$app_resources/"
    cp -R "$package_root/docs" "$app_resources/"
    cp "$package_root/README.md" "$package_root/LICENSE" "$app_resources/"
    cp "$repository_root/build/macos/App-Start.command" "$app_resources/Start DX Manager.command"
    cp "$repository_root/build/macos/APP_FIRST_RUN.txt" "$app_resources/"
    cp "$repository_root/build/macos/APP_FIRST_RUN.txt" "$package_root/"
    cp "$repository_root/scripts/app_icon.icns" "$app_resources/AppIcon.icns"
    chmod 755 "$app_resources/Start DX Manager.command"

    clang -fobjc-arc -fblocks -Wall -Wextra -Werror \
        -arch "$binary_arch" -mmacosx-version-min=14.0 \
        -framework AppKit -framework Foundation -framework ApplicationServices -framework ScreenCaptureKit -framework Carbon \
        "$repository_root/build/macos/AppLauncher.m" "$repository_root/build/macos/GuiApp.m" "$repository_root/build/macos/DXDesktopControls.m" -o "$app_macos/DXManager.Launcher"
    cat > "$app_root/Contents/Info.plist" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>DX Manager</string>
  <key>CFBundleDisplayName</key><string>DX Manager</string>
  <key>CFBundleIdentifier</key><string>io.github.asyouplz.dxmanager</string>
  <key>CFBundleVersion</key><string>$bundle_version</string>
  <key>CFBundleShortVersionString</key><string>$bundle_version</string>
  <key>DXMReleaseVersion</key><string>$version</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleExecutable</key><string>DXManager.Launcher</string>
  <key>CFBundleIconFile</key><string>AppIcon</string>
  <key>LSMinimumSystemVersion</key><string>14.0</string>
  <key>LSUIElement</key><false/>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSLocalNetworkUsageDescription</key><string>DX Manager connects to your phone over Wi-Fi with Android wireless debugging. / 무선 디버깅으로 휴대폰에 연결할 때 사용합니다.</string>
  <key>NSBonjourServices</key><array><string>_adb-tls-connect._tcp</string><string>_adb-tls-pairing._tcp</string><string>_adb._tcp</string></array>
  <key>NSHumanReadableCopyright</key><string>DX Manager by maze; macOS port by kimdongup; community distribution by asyouplz. MIT License.</string>
</dict></plist>
EOF
    plutil -lint "$app_root/Contents/Info.plist"
    assert_architecture "$app_macos/DXManager.Launcher" "$binary_arch" "Finder launcher"
    assert_portable_dependencies "$app_macos/DXManager.Launcher"
    # Payload binaries were signed individually above. Do not re-sign nested tools.
    sign_code "$app_macos/DXManager.Launcher"
    sign_code "$app_root"
    codesign --verify --deep --strict "$app_root"
    for relative_binary in DXManager.Mac tools/adb-proxy/DXMAdbProxy tools/scrcpy/scrcpy tools/scrcpy/adb; do
        cmp "$package_root/$relative_binary" "$app_macos/$relative_binary" ||
            fail "app bundle changed its verified payload: $relative_binary"
    done
    cp -R "$app_root" "$package_root/DX Manager.app"
fi

if [[ $notarize -eq 1 ]]; then
    # One submission registers every signed executable in the package, so
    # Gatekeeper can also verify the portable tools online; the app gets a
    # stapled ticket for offline first launch.
    notary_zip="$work_root/notarize-$package_arch.zip"
    ( cd "$package_parent" && ditto -c -k --keepParent "DX Manager" "$notary_zip" )
    notary_log="$work_root/notary-result.json"
    if ! xcrun notarytool submit "$notary_zip" \
        --key "$DXM_NOTARY_KEY_PATH" --key-id "$DXM_NOTARY_KEY_ID" \
        --issuer "$DXM_NOTARY_ISSUER" --wait --timeout 45m \
        --output-format json > "$notary_log"; then
        cat "$notary_log" >&2 || true
        fail "Apple notarization submission failed"
    fi
    notary_status="$(plutil -extract status raw -o - "$notary_log" 2>/dev/null || true)"
    if [[ "$notary_status" != "Accepted" ]]; then
        notary_id="$(plutil -extract id raw -o - "$notary_log" 2>/dev/null || true)"
        [[ -z "$notary_id" ]] || xcrun notarytool log "$notary_id" \
            --key "$DXM_NOTARY_KEY_PATH" --key-id "$DXM_NOTARY_KEY_ID" \
            --issuer "$DXM_NOTARY_ISSUER" >&2 || true
        fail "Apple notarization status: ${notary_status:-unknown}"
    fi
    echo "Apple notarization accepted."
    if [[ $include_app -eq 1 ]]; then
        xcrun stapler staple "$package_root/DX Manager.app"
        xcrun stapler validate "$package_root/DX Manager.app"
        spctl --assess --type execute --verbose=2 "$package_root/DX Manager.app"
    fi
fi

zip_path="$output_directory/DX-Manager-v$version-macos-$package_arch.zip"
checksum_path="$zip_path.sha256"
staged_zip="$output_staging/$(basename "$zip_path")"
staged_checksum="$output_staging/$(basename "$checksum_path")"
find "$package_root" -exec touch -h -t "$normalized_timestamp" {} +
(
    cd "$package_parent"
    find "DX Manager" -print | LC_ALL=C sort | \
        zip -X -q "$staged_zip" -@
)

archive_metadata="$(unzip -Z1 "$staged_zip" | \
    grep -E '(^|/)\._|^__MACOSX/' | head -n 1 || true)"
[[ -z "$archive_metadata" ]] ||
    fail "macOS metadata file found in portable ZIP: $archive_metadata"

extract_root="$work_root/reextract"
mkdir -p "$extract_root"
ditto -x -k --norsrc --noextattr --noqtn --noacl \
    "$staged_zip" "$extract_root"
reextracted="$extract_root/DX Manager"
[[ -x "$reextracted/DXManager.Mac" ]] || fail "ZIP did not preserve the DX Manager executable bit"
[[ -x "$reextracted/Start DX Manager.command" ]] || fail "ZIP did not preserve the launcher executable bit"
[[ -x "$reextracted/tools/adb-proxy/DXMAdbProxy" ]] || fail "ZIP did not preserve the proxy executable bit"
[[ -x "$reextracted/tools/scrcpy/scrcpy" ]] || fail "ZIP did not preserve the scrcpy executable bit"
[[ -x "$reextracted/tools/scrcpy/adb" ]] || fail "ZIP did not preserve the ADB executable bit"

if [[ "$host_arch" == "$binary_arch" ]]; then
    extracted_smoke_tmp="$work_root/extracted-smoke-tmp"
    mkdir -p "$extracted_smoke_tmp"
    launcher_version="$(TMPDIR="$extracted_smoke_tmp" \
        PATH="/usr/bin:/bin:/usr/sbin:/sbin" \
        "$reextracted/Start DX Manager.command" --version 2>&1)"
    [[ "$launcher_version" == *"$version"* ]] ||
        fail "re-extracted launcher version check failed: $launcher_version"
    # These return before constructing InteractiveHost; TUI/Q would discover
    # connected phones and could start or stop real sessions.
    TMPDIR="$extracted_smoke_tmp" \
        PATH="/usr/bin:/bin:/usr/sbin:/sbin" \
        "$reextracted/Start DX Manager.command" --help >/dev/null
fi

if [[ $include_app -eq 1 ]]; then
    extracted_app="$reextracted/DX Manager.app"
    codesign --verify --deep --strict "$extracted_app"
    if [[ "$host_arch" == "$binary_arch" ]]; then
        app_launcher="$extracted_app/Contents/MacOS/DXManager.Launcher"
        TMPDIR="$extracted_smoke_tmp" "$app_launcher" --verify
        app_version="$(TMPDIR="$extracted_smoke_tmp" "$app_launcher" --version)"
        [[ "$app_version" == *"$version"* ]] || fail "app launcher version mismatch: $app_version"
        TMPDIR="$extracted_smoke_tmp" "$app_launcher" --help >/dev/null
        # Resource tampering must fail without opening Terminal or invoking ADB.
        tampered_app="$work_root/tamper test/한글 DX Manager.app"
        mkdir -p "$(dirname "$tampered_app")"
        cp -R "$extracted_app" "$tampered_app"
        printf '\nmodified test resource\n' >> "$tampered_app/Contents/Resources/README.md"
        if "$tampered_app/Contents/MacOS/DXManager.Launcher" --verify >/dev/null 2>&1; then
            fail "app launcher accepted a modified bundle"
        fi
    fi
    codesign --verify --deep --strict "$extracted_app"
fi

if [[ $include_app -eq 1 ]]; then
    # The DMG holds the verified app from the ZIP and a shortcut for installing it.
    dmg_path="$output_directory/DX-Manager-v$version-macos-$package_arch.dmg"
    staged_dmg="$output_staging/$(basename "$dmg_path")"
    dmg_source="$work_root/dmg"
    mkdir -p "$dmg_source"
    ditto "$extracted_app" "$dmg_source/DX Manager.app"
    ln -s /Applications "$dmg_source/Applications"
    cp "$repository_root/build/macos/APP_FIRST_RUN.txt" "$dmg_source/Read Me.txt"
    for attempt in 1 2 3; do
        # hdiutil can be briefly busy on shared CI machines.
        hdiutil create -quiet -ov -volname "DX Manager $version" -fs HFS+ \
            -format UDZO -srcfolder "$dmg_source" "$staged_dmg" && break
        [[ $attempt -lt 3 ]] || fail "could not create the DMG"
        sleep 3
    done
    if [[ "$sign_identity" != "-" ]]; then
        sign_code "$staged_dmg"
    fi
    if [[ $notarize -eq 1 ]]; then
        xcrun notarytool submit "$staged_dmg" \
            --key "$DXM_NOTARY_KEY_PATH" --key-id "$DXM_NOTARY_KEY_ID" \
            --issuer "$DXM_NOTARY_ISSUER" --wait --timeout 45m
        xcrun stapler staple "$staged_dmg"
        xcrun stapler validate "$staged_dmg"
    fi
    hdiutil verify -quiet "$staged_dmg"
    mkdir -p "$work_root/mount"
    hdiutil attach -quiet -readonly -nobrowse -noautoopen \
        -mountpoint "$work_root/mount" "$staged_dmg"
    dmg_mount="$work_root/mount"
    [[ "$(readlink "$dmg_mount/Applications")" == "/Applications" ]] ||
        fail "the DMG has no Applications shortcut"
    codesign --verify --deep --strict "$dmg_mount/DX Manager.app"
    diff -r "$extracted_app" "$dmg_mount/DX Manager.app" ||
        fail "the DMG app differs from the verified ZIP app"
    if [[ "$host_arch" == "$binary_arch" ]]; then
        TMPDIR="$extracted_smoke_tmp" \
            "$dmg_mount/DX Manager.app/Contents/MacOS/DXManager.Launcher" --verify
    fi
    hdiutil detach -quiet "$dmg_mount" || hdiutil detach -quiet -force "$dmg_mount"
    dmg_mount=""
    dmg_hash="$(sha256_file "$staged_dmg")"
    printf '%s  %s\n' "$dmg_hash" "$(basename "$dmg_path")" > "$staged_dmg.sha256"
fi

zip_hash="$(sha256_file "$staged_zip")"
printf '%s  %s\n' "$zip_hash" "$(basename "$zip_path")" > "$staged_checksum"

previous_zip="$output_staging/previous.zip"
previous_checksum="$output_staging/previous.zip.sha256"
if [[ -e "$zip_path" || -e "$checksum_path" ]]; then
    [[ -f "$zip_path" && -f "$checksum_path" ]] ||
        fail "existing package output is incomplete; keep or remove the ZIP and checksum together"
    mv -- "$zip_path" "$previous_zip" ||
        fail "could not stage the previous portable ZIP for replacement"
    if ! mv -- "$checksum_path" "$previous_checksum"; then
        mv -- "$previous_zip" "$zip_path"
        fail "could not stage the previous checksum; previous outputs were restored"
    fi
fi

if ! mv -- "$staged_zip" "$zip_path"; then
    [[ ! -f "$previous_zip" ]] || mv -- "$previous_zip" "$zip_path"
    [[ ! -f "$previous_checksum" ]] || mv -- "$previous_checksum" "$checksum_path"
    fail "could not publish the verified portable ZIP"
fi
if ! mv -- "$staged_checksum" "$checksum_path"; then
    mv -- "$zip_path" "$staged_zip"
    [[ ! -f "$previous_zip" ]] || mv -- "$previous_zip" "$zip_path"
    [[ ! -f "$previous_checksum" ]] || mv -- "$previous_checksum" "$checksum_path"
    fail "could not publish the portable ZIP checksum; previous outputs were restored"
fi

echo "Portable macOS package: $zip_path"
echo "SHA-256: $zip_hash"
echo "Checksum file: $checksum_path"
if [[ $include_app -eq 1 ]]; then
    mv -f -- "$staged_dmg" "$dmg_path"
    mv -f -- "$staged_dmg.sha256" "$dmg_path.sha256"
    echo "Disk image: $dmg_path"
    echo "SHA-256: $dmg_hash"
fi
