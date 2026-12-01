# FINPALS → TestFlight (Unity Build Automation)

Same pipeline as SHURIKAZE: Unity's Macs build the iOS app from GitHub, sign it, and
`ci/upload_testflight.sh` uploads it to App Store Connect automatically.

| Setting | Value |
|---|---|
| Bundle ID | `com.finpals.game` |
| Version | `1.0.0` (build number set automatically per cloud build) |
| Home-screen name | `FINPALS` (set by the pre-export hook; the editor's productName stays `pocketfish` to protect desktop saves) |
| Orientation | Landscape left / right |
| Unity | 6000.3.22f1 |

## Unity Build Automation → Configurations → Default iOS

**Basic settings**
- Repository branch: `main`
- Unity version: 6000.3.22f1
- Bundle ID: `com.finpals.game`
- Credentials: an App Store provisioning profile for `com.finpals.game` + your Apple Distribution certificate (.p12)

**Advanced settings**
- Pre-Export Method Name: `Finpals.EditorTools.CloudBuildHooks.PreExport`
- Post-Build Script: `ci/upload_testflight.sh`
- Turn ON "Mark build as failed if the post-build script has a non-zero exit code"
- Environment variables (click **Apply** on each row, then **Save changes**):
  - `ASC_KEY_ID` – the 10-character Key ID (the part after `AuthKey_` in the .p8 file name)
  - `ASC_ISSUER_ID` – App Store Connect → Users and Access → Integrations → Issuer ID
  - `ASC_PRIVATE_KEY_BASE64` – the .p8 file, base64 on one line:
    `[Convert]::ToBase64String([IO.File]::ReadAllBytes("AuthKey_XXXXXXXXXX.p8")) | Set-Clipboard`
  - optional `IOS_BUILD_NUMBER_OFFSET` if TestFlight already has higher build numbers

The same App Store Connect API key used for SHURIKAZE works here (it is per team, not per app).

## Behaviour
- No credentials set → upload skipped, build stays green.
- Partly set / invalid / upload fails → build fails with a clear message.
- The IPA's bundle ID must be `com.finpals.game` or the upload is refused.
- Secrets are never printed; the key file is deleted when the script exits.
