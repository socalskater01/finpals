#!/usr/bin/env bash
# FINPALS - Unity Build Automation post-build step: upload the signed iOS IPA to App Store Connect (TestFlight).
#
# Unity Build Automation (UBA) path to enter under
#   Configurations > Default iOS > Advanced Settings > Post-Build Script:
#     ci/upload_testflight.sh
#
# Credentials are read ONLY from environment variables set in the UBA build configuration (never from files in git):
#   ASC_KEY_ID              App Store Connect API Key ID (10 characters, e.g. ABCDE12345)
#   ASC_ISSUER_ID           App Store Connect Issuer ID (UUID)
#   ASC_PRIVATE_KEY_BASE64  The AuthKey_<KEY_ID>.p8 file, base64-encoded on one line (recommended), OR
#   ASC_PRIVATE_KEY         The raw .p8 contents (PEM; literal "\n" sequences are accepted)
# Optional:
#   ASC_EXPECTED_BUNDLE_ID  Bundle id the IPA must have (default com.finpals.game)
#   ASC_APP_APPLE_ID        Numeric Apple ID of the app; when set, uses altool --upload-package instead of --upload-app
#   TESTFLIGHT_UPLOAD       Set to "false" to skip the upload without removing the post-build script
#
# If NONE of the three credentials are set, the upload is skipped (build stays green) with a loud notice.
# If they are only partly set, or invalid, or the upload fails, the script exits non-zero with a clear error.
# The build number is set before export by Finpals.EditorTools.CloudBuildHooks.PreExport (see ci/TESTFLIGHT.md).

set -euo pipefail
set +x            # never trace: commands below handle secrets
umask 077

log()  { printf '[testflight] %s\n' "$*"; }
fail() { printf '[testflight] ERROR: %s\n' "$*" >&2; exit 1; }

PLISTBUDDY="${PLISTBUDDY:-/usr/libexec/PlistBuddy}"
EXPECTED_BUNDLE_ID="${ASC_EXPECTED_BUNDLE_ID:-com.finpals.game}"

# ---------------------------------------------------------------- gate -----
if [[ "${TESTFLIGHT_UPLOAD:-true}" == "false" ]]; then
    log "TESTFLIGHT_UPLOAD=false - upload SKIPPED."
    exit 0
fi

# Copy credentials into non-exported shell variables and remove them from the environment so no child process
# (unzip, xcrun, altool) inherits them. Values are never echoed.
key_id="${ASC_KEY_ID:-}"
issuer_id="${ASC_ISSUER_ID:-}"
key_b64="${ASC_PRIVATE_KEY_BASE64:-}"
key_raw="${ASC_PRIVATE_KEY:-}"
unset ASC_KEY_ID ASC_ISSUER_ID ASC_PRIVATE_KEY_BASE64 ASC_PRIVATE_KEY

have_key=0
[[ -n "$key_b64" || -n "$key_raw" ]] && have_key=1

if [[ -z "$key_id" && -z "$issuer_id" && $have_key -eq 0 ]]; then
    log "============================================================"
    log "App Store Connect credentials are not configured."
    log "TestFlight upload SKIPPED. Set ASC_KEY_ID, ASC_ISSUER_ID and"
    log "ASC_PRIVATE_KEY_BASE64 in the UBA build configuration."
    log "============================================================"
    exit 0
fi

missing=()
[[ -n "$key_id" ]]    || missing+=("ASC_KEY_ID")
[[ -n "$issuer_id" ]] || missing+=("ASC_ISSUER_ID")
[[ $have_key -eq 1 ]] || missing+=("ASC_PRIVATE_KEY_BASE64 (or ASC_PRIVATE_KEY)")
if (( ${#missing[@]} > 0 )); then
    fail "credentials partly configured; missing: ${missing[*]}"
fi

# Trim whitespace that copy/paste tends to add.
key_id="$(printf '%s' "$key_id" | tr -d '[:space:]')"
issuer_id="$(printf '%s' "$issuer_id" | tr -d '[:space:]')"
[[ "$key_id" =~ ^[A-Z0-9]{8,12}$ ]] || fail "ASC_KEY_ID does not look like an App Store Connect key id (value not shown)."
[[ "$issuer_id" =~ ^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$ ]] \
    || fail "ASC_ISSUER_ID does not look like a UUID (value not shown)."

# ----------------------------------------------------------- locate IPA -----
player="${UNITY_PLAYER_PATH:-}"
[[ -n "$player" ]] || fail "UNITY_PLAYER_PATH is not set; this script must run as a Unity Build Automation post-build script."
if [[ -d "$player" ]]; then
    ipa="$(find "$player" -maxdepth 2 -type f -name '*.ipa' | head -n 1)"
    [[ -n "$ipa" ]] || fail "no .ipa found under UNITY_PLAYER_PATH ($player). Is this an iOS build with signing enabled?"
else
    ipa="$player"
fi
[[ -f "$ipa" ]] || fail "IPA not found at: $ipa"
[[ "$ipa" == *.ipa ]] || fail "UNITY_PLAYER_PATH is not an .ipa file: $ipa"
ipa="$(cd "$(dirname "$ipa")" && pwd)/$(basename "$ipa")"   # absolute; we cd later
log "IPA: $ipa ($(du -h "$ipa" | cut -f1))"

# ----------------------------------------------------------- workspace ------
work="$(mktemp -d "${TMPDIR:-/tmp}/testflight.XXXXXX")"
cleanup() { rm -rf "$work"; }
trap cleanup EXIT INT TERM HUP

# ------------------------------------------------------- inspect the IPA ----
plist_entry="$(unzip -Z1 "$ipa" | grep -E '^Payload/[^/]+\.app/Info\.plist$' | head -n 1 || true)"
[[ -n "$plist_entry" ]] || fail "IPA has no Payload/<App>.app/Info.plist - not a valid iOS archive."
unzip -p "$ipa" "$plist_entry" > "$work/Info.plist"
[[ -x "$PLISTBUDDY" ]] || fail "PlistBuddy not found at $PLISTBUDDY (expected on macOS)."
plist() { "$PLISTBUDDY" -c "Print :$1" "$work/Info.plist" 2>/dev/null || true; }
bundle_id="$(plist CFBundleIdentifier)"
short_version="$(plist CFBundleShortVersionString)"
build_number="$(plist CFBundleVersion)"
log "Bundle id: ${bundle_id:-?}  version: ${short_version:-?}  build: ${build_number:-?}"
[[ "$bundle_id" == "$EXPECTED_BUNDLE_ID" ]] \
    || fail "IPA bundle id '$bundle_id' != expected '$EXPECTED_BUNDLE_ID' (set ASC_EXPECTED_BUNDLE_ID to override)."
[[ "$build_number" =~ ^[0-9]+(\.[0-9]+){0,2}$ ]] || fail "CFBundleVersion '$build_number' is not a valid build number."
[[ "$build_number" != "0" ]] \
    || fail "CFBundleVersion is 0 - the pre-export build-number hook did not run (see ci/TESTFLIGHT.md)."

# --------------------------------------------------- materialise the key ----
# altool looks for AuthKey_<KEY_ID>.p8 in ./private_keys and in $API_PRIVATE_KEYS_DIR. Both point at a private
# temp directory that is deleted on exit, so the key never lands in the workspace or the home directory.
mkdir -p "$work/private_keys"
key_file="$work/private_keys/AuthKey_${key_id}.p8"
if [[ -n "$key_b64" ]]; then
    clean_b64="$(printf '%s' "$key_b64" | tr -d '[:space:]')"
    if ! printf '%s' "$clean_b64" | base64 --decode > "$key_file" 2>/dev/null; then
        printf '%s' "$clean_b64" | base64 -D > "$key_file" 2>/dev/null \
            || fail "ASC_PRIVATE_KEY_BASE64 is not valid base64."
    fi
else
    printf '%b\n' "$key_raw" > "$key_file"     # %b turns literal "\n" into newlines
fi
unset key_b64 key_raw clean_b64
grep -q -- '-----BEGIN PRIVATE KEY-----' "$key_file" && grep -q -- '-----END PRIVATE KEY-----' "$key_file" \
    || fail "the private key is not a valid .p8 (expected BEGIN/END PRIVATE KEY lines)."
chmod 600 "$key_file"
export API_PRIVATE_KEYS_DIR="$work/private_keys"

# ---------------------------------------------------------------- upload ----
command -v xcrun >/dev/null 2>&1 || fail "xcrun not found - this script must run on a macOS build agent with Xcode."
xcrun --find altool >/dev/null 2>&1 || fail "altool not found in the active Xcode (xcrun --find altool)."

args=(--type ios --file "$ipa" --apiKey "$key_id" --apiIssuer "$issuer_id")
if [[ -n "${ASC_APP_APPLE_ID:-}" ]]; then
    [[ "$ASC_APP_APPLE_ID" =~ ^[0-9]+$ ]] || fail "ASC_APP_APPLE_ID must be the numeric Apple ID of the app."
    args=(--upload-package "${args[@]}" --apple-id "$ASC_APP_APPLE_ID" --bundle-id "$bundle_id"
          --bundle-version "$build_number" --bundle-short-version-string "$short_version")
    log "Uploading with altool --upload-package ..."
else
    args=(--upload-app "${args[@]}")
    log "Uploading with altool --upload-app ..."
fi

set +e
( cd "$work" && xcrun altool "${args[@]}" ) > "$work/altool.log" 2>&1
status=$?
set -e

# Print altool's output with the key id / issuer id masked.
out="$(cat "$work/altool.log")"
out="${out//$key_id/***}"
out="${out//$issuer_id/***}"
printf '%s\n' "$out" | sed 's/^/[altool] /'

(( status == 0 )) || fail "App Store Connect upload FAILED (altool exit $status). See the [altool] lines above."
grep -qiE 'UPLOAD SUCCEEDED|No errors uploading' <<<"$out" \
    || fail "altool exited 0 but did not report a successful upload. See the [altool] lines above."

log "Upload succeeded: $bundle_id $short_version ($build_number). It appears in TestFlight after Apple finishes processing."
