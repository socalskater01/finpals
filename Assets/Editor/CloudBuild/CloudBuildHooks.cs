// FINPALS - Unity Build Automation hooks (editor-only; compiled only on UBA build agents).
//
// UBA: Configurations > Default iOS > Advanced Settings > Pre-Export Method Name:
//   Finpals.EditorTools.CloudBuildHooks.PreExport
//
// 1. Sets the iOS build number (CFBundleVersion) to the UBA build number before Unity exports the Xcode project, so every
//    UBA build gets a new, higher build number that App Store Connect / TestFlight will accept.
//    Optional UBA environment variable IOS_BUILD_NUMBER_OFFSET adds a fixed offset (use it if TestFlight already has
//    builds numbered higher than the UBA counter).
// 2. Names the app FINPALS on the home screen. The project's productName stays "pocketfish" on purpose (changing it in
//    the editor would move the desktop PlayerPrefs save), so it's only changed here, on the cloud build machine.
// Signing settings are not touched.
#if UNITY_CLOUD_BUILD
using System;
using UnityEditor;
using UnityEngine;

namespace Finpals.EditorTools
{
    public static class CloudBuildHooks
    {
        public const string DisplayName = "FINPALS";

        public static void PreExport(UnityEngine.CloudBuild.BuildManifestObject manifest)
        {
            if (!manifest.TryGetValue("buildNumber", out string raw) || !int.TryParse(raw, out int uba))
                throw new InvalidOperationException("[CloudBuildHooks] UBA manifest has no numeric buildNumber.");

            int offset = 0;
            string env = Environment.GetEnvironmentVariable("IOS_BUILD_NUMBER_OFFSET");
            if (!string.IsNullOrWhiteSpace(env) && !int.TryParse(env.Trim(), out offset))
                throw new InvalidOperationException("[CloudBuildHooks] IOS_BUILD_NUMBER_OFFSET must be an integer.");

            int build = uba + offset;
            if (build <= 0) throw new InvalidOperationException("[CloudBuildHooks] computed iOS build number must be > 0.");

            PlayerSettings.iOS.buildNumber = build.ToString();
            PlayerSettings.productName = DisplayName;
            Debug.Log($"[CloudBuildHooks] iOS build number = {build} (UBA #{uba} + offset {offset}), version {PlayerSettings.bundleVersion}, name {DisplayName}");
        }
    }
}
#endif
