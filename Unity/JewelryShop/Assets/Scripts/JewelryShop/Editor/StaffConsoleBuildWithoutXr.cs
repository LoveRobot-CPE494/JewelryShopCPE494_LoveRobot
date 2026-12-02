using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.XR.Management;

namespace JewelryShop.Editor
{
    /// <summary>
    /// Keeps XR out of the Staff Console's Windows build (Q-12 #247). "Initialize XR on Startup" is
    /// one switch for all of Windows, and the Storefront needs it on over Quest Link, so a Staff
    /// Console on the same PC took the headset. ADR-0009: the Windows build has no XR rig.
    /// </summary>
    internal sealed class StaffConsoleBuildWithoutXr : BuildPlayerProcessor,
        IPreprocessBuildWithReport
    {
        private const string StaffConsoleScene = "Assets/Scenes/StaffConsole.unity";
        // XR Plug-in Management's own keys; it rewrites both on every build.
        private const string BootSettingsKey = "xr-boot-settings";
        private const string PreInitLibraryKey = "xrsdk-pre-init-library";

        private static bool s_isStaffConsole;

        // Late: XR Plug-in Management (order 0) adds what this takes out.
        public override int callbackOrder => 10000;

        /// <summary>Runs before every preprocess step: the only place the scene list is known.</summary>
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            var options = context.BuildPlayerOptions;
            s_isStaffConsole = IsStaffConsoleBuild(options.target, options.scenes);
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!s_isStaffConsole) return;
            s_isStaffConsole = false; // never carried into the next build
            PlayerSettings.SetPreloadedAssets(PlayerSettings.GetPreloadedAssets()
                .Where(asset => !(asset is XRGeneralSettings)).ToArray());

            var target = BuildPipeline.GetBuildTargetName(report.summary.platform);
            EditorUserBuildSettings.SetPlatformSettings(target, BootSettingsKey,
                WithoutBootSetting(
                    EditorUserBuildSettings.GetPlatformSettings(target, BootSettingsKey),
                    PreInitLibraryKey));
            Debug.Log("Staff Console build: XR left out, it never takes the headset.");
        }

        /// <summary>A Windows build that starts in the Staff Console.</summary>
        internal static bool IsStaffConsoleBuild(BuildTarget target, IReadOnlyList<string> scenes) =>
            target == BuildTarget.StandaloneWindows64 && scenes != null && scenes.Count > 0
            && string.Equals(scenes[0], StaffConsoleScene, StringComparison.OrdinalIgnoreCase);

        /// <summary>Boot settings are "key:value;key:value"; drops one key.</summary>
        internal static string WithoutBootSetting(string settings, string key) =>
            string.Join(";", (settings ?? "").Split(';')
                .Where(setting => setting.Split(':')[0] != key));
    }
}
