using System.Collections.Generic;
using System.IO;
using JewelryShop.Core;
using NUnit.Framework;
using UnityEngine;

namespace JewelryShop.Tests
{
    /// <summary>
    /// The Teleop messages the Quest sends have the shape of the shared contract examples
    /// (Dobot/contract/teleop_examples.json), compared as parsed JSON.
    /// </summary>
    [TestFixture]
    public sealed class TeleopContractTests
    {
        private static IEnumerable<TestCaseData> Cases()
        {
            yield return new TestCaseData("engage", TeleopMessages.Engage(0f, 1f, 0.3f));
            yield return new TestCaseData("engage_yaw_scale",
                TeleopMessages.Engage(0f, 1f, 0.3f, 90f, 0.5f));
            yield return new TestCaseData("pose_headset", TeleopMessages.Pose(0f, 1f, 0.35f));
            yield return new TestCaseData("release", TeleopMessages.Release);
            yield return new TestCaseData("stop", TeleopMessages.Stop);
            yield return new TestCaseData("home", TeleopMessages.Home);
            yield return new TestCaseData("grip_on", TeleopMessages.Grip(true));
            yield return new TestCaseData("grip_off", TeleopMessages.Grip(false));
            yield return new TestCaseData("pump_suck", TeleopMessages.Pump(PumpMode.Suck));
            yield return new TestCaseData("pump_off", TeleopMessages.Pump(PumpMode.Off));
            yield return new TestCaseData("pump_blow", TeleopMessages.Pump(PumpMode.Blow));
        }

        [TestCaseSource(nameof(Cases))]
        public void Message_EncodedByTheQuest_MatchesTheContractExample(
            string example, string message)
        {
            Assert.That(Canon(Parse(message)), Is.EqualTo(Canon(Command(example))));
        }

        private static object Command(string name)
        {
            var contract = (Dictionary<string, object>)Parse(File.ReadAllText(Path.GetFullPath(
                Path.Combine(Application.dataPath, "..", "..", "..", "Dobot", "contract",
                    "teleop_examples.json"))));
            foreach (Dictionary<string, object> example in (List<object>)contract["commands"])
                if ((string)example["name"] == name) return example["message"];
            Assert.Fail("no contract example " + name);
            return null;
        }

        private static object Parse(string json)
        {
            Assert.That(JsonLite.TryParse(json, out var value), Is.True, json);
            return value;
        }

        // Key-sorted text so two parsed trees compare by value.
        private static string Canon(object node)
        {
            if (!(node is Dictionary<string, object> fields))
                return node == null ? "null" : node.GetType().Name + ":" + node;
            var keys = new List<string>(fields.Keys);
            keys.Sort(string.CompareOrdinal);
            var parts = new List<string>();
            foreach (var key in keys) parts.Add(key + "=" + Canon(fields[key]));
            return "{" + string.Join(",", parts) + "}";
        }
    }
}
