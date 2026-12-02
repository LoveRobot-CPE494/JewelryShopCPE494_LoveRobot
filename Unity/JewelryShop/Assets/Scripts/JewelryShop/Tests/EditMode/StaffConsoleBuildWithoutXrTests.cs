using JewelryShop.Editor;
using NUnit.Framework;
using UnityEditor;

namespace JewelryShop.Tests
{
    /// <summary>The Staff Console build must not take the headset (Q-12 #247).</summary>
    [TestFixture]
    public sealed class StaffConsoleBuildWithoutXrTests
    {
        private const string StaffConsole = "Assets/Scenes/StaffConsole.unity";
        private const string Storefront = "Assets/Scenes/Storefront.unity";

        [TestCase(BuildTarget.StandaloneWindows64, StaffConsole, true)]
        [TestCase(BuildTarget.StandaloneWindows64, Storefront, false)]
        [TestCase(BuildTarget.StandaloneWindows64, "Assets/Scenes/Teleop.unity", false)]
        [TestCase(BuildTarget.Android, StaffConsole, false)]
        public void IsStaffConsoleBuild_OnlyWindowsStartingInTheStaffConsole(
            BuildTarget target, string firstScene, bool expected)
        {
            Assert.That(StaffConsoleBuildWithoutXr.IsStaffConsoleBuild(
                target, new[] { firstScene }), Is.EqualTo(expected));
        }

        [Test]
        public void IsStaffConsoleBuild_StorefrontFirst_KeepsXr()
        {
            Assert.That(StaffConsoleBuildWithoutXr.IsStaffConsoleBuild(
                BuildTarget.StandaloneWindows64, new[] { Storefront, StaffConsole }), Is.False);
        }

        [Test]
        public void IsStaffConsoleBuild_NoScenes_KeepsXr()
        {
            Assert.That(StaffConsoleBuildWithoutXr.IsStaffConsoleBuild(
                BuildTarget.StandaloneWindows64, null), Is.False);
        }

        [TestCase("pre:UnityOpenXR;other:1", "other:1")]
        [TestCase("other:1;pre:UnityOpenXR", "other:1")]
        [TestCase("pre:UnityOpenXR", "")]
        [TestCase("other:1", "other:1")]
        [TestCase(null, "")]
        public void WithoutBootSetting_DropsOnlyThatKey(string settings, string expected)
        {
            Assert.That(StaffConsoleBuildWithoutXr.WithoutBootSetting(settings, "pre"),
                Is.EqualTo(expected));
        }
    }
}
