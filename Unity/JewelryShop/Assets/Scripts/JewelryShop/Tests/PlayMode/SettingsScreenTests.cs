using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Core;
using JewelryShop.Networking;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class SettingsScreenPlayTests
    {
        private string _key, _robotKey, _autoKey;
        private GameObject _go;

        [SetUp]
        public void SetUp()
        {
            _key = HostAddressStore.Key;
            _robotKey = HostAddressStore.RobotKey;
            _autoKey = HostAddressStore.AutomaticKey;
            HostAddressStore.Key = "JewelryShop.Tests.Settings.Host";
            HostAddressStore.RobotKey = "JewelryShop.Tests.Settings.Robot";
            HostAddressStore.AutomaticKey = "JewelryShop.Tests.Settings.Auto";
            DeleteKeys();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.Destroy(_go);
            DeleteKeys();
            HostAddressStore.Key = _key;
            HostAddressStore.RobotKey = _robotKey;
            HostAddressStore.AutomaticKey = _autoKey;
        }

        private static void DeleteKeys()
        {
            PlayerPrefs.DeleteKey(HostAddressStore.Key);
            PlayerPrefs.DeleteKey(HostAddressStore.RobotKey);
            PlayerPrefs.DeleteKey(HostAddressStore.AutomaticKey);
        }

        private SettingsScreen Make()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Host Address Config not wired"));
            LogAssert.Expect(LogType.Warning, new Regex("Staff Link not wired"));
            LogAssert.Expect(LogType.Warning, new Regex("unwired: host field"));
            _go = new GameObject("Settings");
            return _go.AddComponent<SettingsScreen>();
        }

        private static void Type(SettingsScreen s, string text)
        {
            s.Clear();
            foreach (var c in text) s.PressKey(c);
            s.Commit();
        }

        [UnityTest]
        public IEnumerator Commit_ValidIPv4_SavesHostAndRobotSeparately()
        {
            var s = Make();
            yield return null;
            s.SelectField(AddressField.Host);
            Type(s, "10.0.0.5");
            s.SelectField(AddressField.Robot);
            Type(s, "10.0.0.6");
            Assert.That(HostAddressStore.Typed(null), Is.EqualTo("10.0.0.5"));
            Assert.That(HostAddressStore.TypedRobot(null), Is.EqualTo("10.0.0.6"));
        }

        [UnityTest]
        public IEnumerator HostField_ShowsTypingThenTheAddressInForce()
        {
            var s = Make();
            var text = new GameObject("text").AddComponent<TMPro.TextMeshPro>();
            text.transform.SetParent(_go.transform);
            typeof(SettingsScreen).GetField("_hostFieldText",
                BindingFlags.NonPublic | BindingFlags.Instance).SetValue(s, text);
            s.Clear();
            s.PressKey('7'); // typed before any field was chosen: still visible
            yield return null;
            Assert.That(text.text, Is.EqualTo("7_"));
            Type(s, "10.0.0.5");
            yield return null;
            Assert.That(text.text, Is.EqualTo("10.0.0.5"));
        }

        [UnityTest]
        public IEnumerator Commit_InvalidEntry_IsRejectedAndNothingSaved()
        {
            var s = Make();
            yield return null;
            s.SelectField(AddressField.Host);
            Type(s, "300.1.1.1");
            Assert.That(HostAddressStore.Typed(null), Is.Null);
        }

        [UnityTest]
        public IEnumerator Checkbox_SetAutomatic_Persists()
        {
            var s = Make();
            yield return null;
            Assert.That(HostAddressStore.Automatic, Is.False);
            s.SetAutomatic(true);
            Assert.That(HostAddressStore.Automatic, Is.True);
            s.SetAutomatic(false);
            Assert.That(HostAddressStore.Automatic, Is.False);
            s.SetAutomatic(true);
            Assert.That(HostAddressStore.Automatic, Is.True);
        }

        [UnityTest]
        public IEnumerator ResetToDefaultIp_WhileEditing_SavesDefaultsEndsEditKeepsAutomatic()
        {
            var s = Make();
            var config = ScriptableObject.CreateInstance<HostAddressConfig>();
            typeof(SettingsScreen)
                .GetField("_config", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(s, config);
            var text = new GameObject("text").AddComponent<TMPro.TextMeshPro>();
            text.transform.SetParent(_go.transform);
            typeof(SettingsScreen).GetField("_hostFieldText",
                BindingFlags.NonPublic | BindingFlags.Instance).SetValue(s, text);
            yield return null;
            s.SetAutomatic(true);
            s.SelectField(AddressField.Host);
            Type(s, "10.0.0.5");
            s.PressKey('9'); // an edit in progress
            s.ResetToDefaultIp();
            yield return null;
            Assert.That(HostAddressStore.Typed(null), Is.EqualTo("127.0.0.1"));
            Assert.That(HostAddressStore.TypedRobot(null), Is.EqualTo("127.0.0.1"));
            Assert.That(HostAddressStore.Automatic, Is.True);
            Assert.That(text.text, Is.EqualTo("127.0.0.1"));
            Object.DestroyImmediate(config);
        }
    }
}
