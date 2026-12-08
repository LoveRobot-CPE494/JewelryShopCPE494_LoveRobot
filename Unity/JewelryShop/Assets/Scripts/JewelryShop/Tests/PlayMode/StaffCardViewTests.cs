using System.Collections;
using JewelryShop.Core;
using JewelryShop.StaffConsole;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class StaffCardViewTests
    {
        private StaffCardView _view;

        [SetUp]
        public void SetUp() => _view = StaffCardView.Create(null, StaffCardHint.Label("G"));

        [TearDown]
        public void TearDown() => Object.Destroy(_view.gameObject);

        [UnityTest]
        public IEnumerator Show_FollowsTheCardPose_ThenHideHidesItAll()
        {
            Assert.That(_view.gameObject.activeSelf, Is.False, "starts hidden");

            var rotation = Quaternion.Euler(10f, 40f, 75f);
            _view.Show(new Vector3(1f, 0.8f, 2f), rotation);
            yield return null;
            Assert.That(_view.gameObject.activeSelf, Is.True);
            Assert.That(_view.Card.position, Is.EqualTo(new Vector3(1f, 0.8f, 2f)));
            Assert.That(Quaternion.Angle(_view.Card.rotation, rotation), Is.LessThan(0.01f));
            Assert.That(_view.Label.transform.position.y, Is.GreaterThan(0.8f), "label above");
            Assert.That(_view.Label.text, Does.Contain("Card dropped"));
            Assert.That(_view.Card.GetComponent<Collider>(), Is.Null, "clicks pass through");

            var turned = Quaternion.Euler(0f, 90f, 0f);
            _view.Show(new Vector3(-1f, 0.1f, 0f), turned);
            yield return null;
            Assert.That(_view.Card.position, Is.EqualTo(new Vector3(-1f, 0.1f, 0f)));
            Assert.That(Quaternion.Angle(_view.Card.rotation, turned), Is.LessThan(0.01f));

            _view.Hide(); // what StaffCardHelp does once the card is back in the Card Pocket
            Assert.That(_view.gameObject.activeSelf, Is.False);
        }

        // The Staff Console's Staff Camera is not tagged MainCamera, so it is handed over.
        [UnityTest]
        public IEnumerator Label_FacingCameraSet_TurnsLikeThatCamera()
        {
            var staffCamera = new GameObject("staff camera").transform;
            staffCamera.rotation = Quaternion.Euler(30f, -60f, 0f);
            _view.FacingCamera = staffCamera;
            _view.Show(Vector3.zero, Quaternion.identity);
            yield return null;

            Assert.That(Quaternion.Angle(_view.Label.transform.rotation, staffCamera.rotation),
                Is.LessThan(0.01f));
            Object.Destroy(staffCamera.gameObject);
        }
    }
}
