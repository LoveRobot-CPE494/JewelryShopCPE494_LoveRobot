using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace JewelryShop.Tests
{
    // What the Customer sees: the Order Panel and its refusal message turned towards them (#301).
    [TestFixture]
    public class PanelFacerTests
    {
        private Transform _head;
        private Transform _message;
        private GameObject _panel;

        [SetUp]
        public void SetUp()
        {
            _head = new GameObject("Head").transform;
            _message = new GameObject("Message").transform;
            _message.position = new Vector3(0f, 1.3f, -0.1f);
            _panel = new GameObject("Panel");
            _panel.SetActive(false);
            _panel.transform.position = new Vector3(0f, 1.7f, 0f);
            _panel.transform.rotation = Quaternion.Euler(0f, 46f, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_head.gameObject);
            Object.Destroy(_message.gameObject);
            Object.Destroy(_panel);
        }

        private void Enable(Transform head, params Transform[] followers)
        {
            var facer = _panel.AddComponent<PanelFacer>();
            Set(facer, "_head", head);
            Set(facer, "_followers", followers);
            _panel.SetActive(true);
        }

        private static void Set(PanelFacer facer, string field, object value) =>
            typeof(PanelFacer).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(facer, value);

        [UnityTest]
        public IEnumerator Enabled_FirstUpdate_PanelAndMessageFaceTheHeadInPlace()
        {
            _head.position = new Vector3(-2f, 0.4f, 0f); // low: the panel must not tilt
            Enable(_head, _message);
            yield return null;
            var expected = Quaternion.Euler(0f, 90f, 0f);
            Assert.That(Quaternion.Angle(_panel.transform.rotation, expected), Is.LessThan(0.1f));
            Assert.That(Quaternion.Angle(_message.rotation, expected), Is.LessThan(0.1f));
            Assert.That(_panel.transform.position, Is.EqualTo(new Vector3(0f, 1.7f, 0f)));
            Assert.That(_message.position, Is.EqualTo(new Vector3(0f, 1.3f, -0.1f)));
        }

        [UnityTest]
        public IEnumerator HeadHeight_Changes_YawStays()
        {
            _head.position = new Vector3(-2f, 0.4f, 0f);
            Enable(_head, _message);
            yield return null;
            var before = _panel.transform.rotation;
            _head.position = new Vector3(-2f, 2.5f, 0f);
            yield return null;
            Assert.That(Quaternion.Angle(_panel.transform.rotation, before), Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator FollowerUnwired_PanelStillFacesAndWarnsOnce()
        {
            LogAssert.Expect(LogType.Warning, new Regex("PanelFacer: a follower is unwired"));
            _head.position = new Vector3(-2f, 1.7f, 0f);
            Enable(_head, new Transform[] { null });
            yield return null;
            yield return null;
            Assert.That(Quaternion.Angle(_panel.transform.rotation,
                Quaternion.Euler(0f, 90f, 0f)), Is.LessThan(0.1f));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator NoHeadAndNoCamera_WarnsOnceAndKeepsTheFixedAngle()
        {
            Assume.That(Camera.main, Is.Null);
            LogAssert.Expect(LogType.Warning, new Regex("PanelFacer: no head"));
            Enable(null, _message);
            yield return null;
            yield return null;
            Assert.That(Quaternion.Angle(_panel.transform.rotation,
                Quaternion.Euler(0f, 46f, 0f)), Is.LessThan(0.1f));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
