using System.Collections.Generic;
using JewelryShop.Core;
using JewelryShop.Networking;
using JewelryShop.Storefront;
using NUnit.Framework;
using UnityEngine;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class MusicTests
    {
        private string _on, _muted, _volume;

        [SetUp]
        public void SetUp()
        {
            _on = MusicStore.OnKey; _muted = MusicStore.MutedKey; _volume = MusicStore.VolumeKey;
            MusicStore.OnKey = "JewelryShop.Tests.MusicOn";
            MusicStore.MutedKey = "JewelryShop.Tests.MusicMuted";
            MusicStore.VolumeKey = "JewelryShop.Tests.MusicVolume";
            DeleteKeys();
        }

        [TearDown]
        public void TearDown()
        {
            DeleteKeys();
            MusicStore.OnKey = _on; MusicStore.MutedKey = _muted; MusicStore.VolumeKey = _volume;
        }

        private static void DeleteKeys()
        {
            PlayerPrefs.DeleteKey(MusicStore.OnKey);
            PlayerPrefs.DeleteKey(MusicStore.MutedKey);
            PlayerPrefs.DeleteKey(MusicStore.VolumeKey);
        }

        private static MusicMixer NewMixer(float volume = 0.2f)
        {
            var mixer = new MusicMixer(MusicSettings.Defaults);
            mixer.SetPlayback(true, false, volume);
            return mixer;
        }

        private static void Run(MusicMixer mixer, float seconds)
        {
            for (var t = 0f; t < seconds; t += 0.1f) mixer.Tick(0.1f);
        }

        [Test]
        public void Volume_NoStaffCall_IsNormal()
        {
            var mixer = NewMixer();
            mixer.SetCallActive(MusicMixer.IsDucking(StaffCallState.Idle));
            Run(mixer, 2f);
            Assert.That(mixer.Volume, Is.EqualTo(0.2f).Within(1e-4f));
        }

        [Test]
        public void Volume_StaffCallActive_IsQuarterOfNormal()
        {
            var mixer = NewMixer();
            mixer.SetCallActive(true);
            Run(mixer, 2f);
            Assert.That(mixer.Volume, Is.EqualTo(0.05f).Within(1e-4f));
        }

        [TestCase(StaffCallState.Idle, false)]
        [TestCase(StaffCallState.Calling, false)]
        [TestCase(StaffCallState.Incoming, false)]
        [TestCase(StaffCallState.StaffComing, true)]
        [TestCase(StaffCallState.InCall, true)]
        [TestCase(StaffCallState.Serving, true)]
        public void IsDucking_DucksFromAnsweredUntilCallEnds(StaffCallState state, bool expected)
        {
            Assert.That(MusicMixer.IsDucking(state), Is.EqualTo(expected));
        }

        [Test]
        public void Volume_Fades_RatherThanJumps()
        {
            var mixer = NewMixer();
            mixer.SetCallActive(true);
            mixer.Tick(0.1f);
            Assert.That(mixer.Volume, Is.LessThan(0.2f).And.GreaterThan(0.05f));
            var ducked = mixer.Volume;
            mixer.SetCallActive(false);
            mixer.Tick(0.05f);
            Assert.That(mixer.Volume, Is.GreaterThan(ducked).And.LessThan(0.2f));
        }

        [Test]
        public void Volume_FadeTakesFadeSeconds()
        {
            var mixer = NewMixer();
            mixer.SetCallActive(true);
            Run(mixer, 0.5f);
            Assert.That(mixer.Volume, Is.GreaterThan(0.05f));
            Run(mixer, 0.6f);
            Assert.That(mixer.Volume, Is.EqualTo(0.05f).Within(1e-4f));
        }

        [Test]
        public void Volume_NothingConnected_FallsBackToNormal()
        {
            var mixer = NewMixer();
            mixer.SetCallActive(true);
            Run(mixer, 2f);
            mixer.SetCallActive(MusicMixer.IsDucking(null)); // no session: nothing connected
            Run(mixer, 2f);
            Assert.That(MusicMixer.IsDucking(null), Is.False);
            Assert.That(mixer.Volume, Is.EqualTo(0.2f).Within(1e-4f));
        }

        [Test]
        public void Settings_OutOfRange_ClampedWithWarnings()
        {
            var settings = MusicSettings.Defaults;
            settings.DefaultVolume = 3f;
            settings.DuckFraction = -1f;
            settings.FadeSeconds = 0f;
            var warnings = new List<string>();
            var valid = settings.Validated(warnings);
            Assert.That(valid.DefaultVolume, Is.EqualTo(1f));
            Assert.That(valid.DuckFraction, Is.EqualTo(0f));
            Assert.That(valid.FadeSeconds, Is.EqualTo(MusicSettings.Defaults.FadeSeconds));
            Assert.That(warnings.Count, Is.EqualTo(3));
        }

        [Test]
        public void Settings_DistancesUnset_FallBackToDefaults()
        {
            var settings = MusicSettings.Defaults;
            settings.NearMeters = 0f;
            settings.FarMeters = 0f;
            var warnings = new List<string>();
            var valid = settings.Validated(warnings);
            Assert.That(valid.NearMeters, Is.EqualTo(1.5f));
            Assert.That(valid.FarMeters, Is.EqualTo(15f));
            Assert.That(warnings.Count, Is.EqualTo(2));
        }

        [Test]
        public void Settings_FarBelowNear_FarFallsBack()
        {
            var settings = MusicSettings.Defaults;
            settings.NearMeters = 20f;
            settings.FarMeters = 10f;
            Assert.That(settings.Validated(new List<string>()).FarMeters, Is.EqualTo(20.5f));
        }

        [Test]
        public void Store_NothingSaved_IsOnUnmutedAtDefaultVolume()
        {
            Assert.That(MusicStore.IsOn, Is.True);
            Assert.That(MusicStore.IsMuted, Is.False);
            Assert.That(MusicStore.Volume(0.2f), Is.EqualTo(0.2f));
        }

        [Test]
        public void Store_OffMuteVolume_ChangeTargetVolumeAndAreRemembered()
        {
            var mixer = NewMixer();
            MusicStore.SetVolume(0.6f);
            MusicStore.Apply(mixer, 0.2f);
            Assert.That(mixer.Volume, Is.EqualTo(0.6f).Within(1e-4f));

            MusicStore.SetMuted(true);
            MusicStore.Apply(mixer, 0.2f);
            Assert.That(mixer.Volume, Is.EqualTo(0f));

            MusicStore.SetMuted(false);
            MusicStore.SetOn(false);
            MusicStore.Apply(mixer, 0.2f);
            Assert.That(mixer.Volume, Is.EqualTo(0f));

            // A new run reads the same values back from PlayerPrefs.
            Assert.That(MusicStore.IsOn, Is.False);
            Assert.That(MusicStore.IsMuted, Is.False);
            Assert.That(MusicStore.Volume(0.2f), Is.EqualTo(0.6f).Within(1e-4f));
        }

        [Test]
        public void Store_Setters_RaiseChangedAndClampVolume()
        {
            var raised = 0;
            void Count() => raised++;
            MusicStore.Changed += Count;
            MusicStore.SetOn(false);
            MusicStore.SetMuted(true);
            MusicStore.SetVolume(5f);
            MusicStore.Changed -= Count;
            Assert.That(raised, Is.EqualTo(3));
            Assert.That(MusicStore.Volume(0.2f), Is.EqualTo(1f));
        }

        [Test]
        public void NextTrack_NothingPlayedYet_CanPickEveryTrack()
        {
            for (var random = 0; random < 5; random++)
                Assert.That(MusicShuffle.Next(5, -1, random), Is.EqualTo(random));
        }

        [Test]
        public void NextTrack_AfterATrack_PicksEveryOtherButNeverTheSame()
        {
            for (var last = 0; last < 5; last++)
            {
                var picked = new HashSet<int>();
                for (var random = 0; random < 4; random++)
                    picked.Add(MusicShuffle.Next(5, last, random));
                Assert.That(picked.Count, Is.EqualTo(4));
                Assert.That(picked, Has.No.Member(last));
                Assert.That(picked, Is.All.InRange(0, 4));
            }
        }

        [Test]
        public void NextTrack_OneTrack_RepeatsIt() =>
            Assert.That(MusicShuffle.Next(1, 0, 7), Is.EqualTo(0));

        [Test]
        public void NextTrack_NoTracks_IsNone() =>
            Assert.That(MusicShuffle.Next(0, -1, 3), Is.EqualTo(-1));

        [Test]
        public void Follower_StaffTrack_IsFollowedAtItsPosition()
        {
            var follower = new MusicFollower();
            follower.Receive(new MusicTrackState("A", 30f), 100);
            Assert.That(follower.TryGetTarget(101.5, out var target), Is.True);
            Assert.That(target.TrackName, Is.EqualTo("A"));
            Assert.That(target.PositionSeconds, Is.EqualTo(31.5f).Within(1e-3f));
        }

        [Test]
        public void Follower_NothingReceived_PlaysItsOwn() =>
            Assert.That(new MusicFollower().TryGetTarget(5, out _), Is.False);

        [Test]
        public void Follower_LinkDropped_PlaysItsOwnUntilReconnect()
        {
            var follower = new MusicFollower();
            follower.Receive(new MusicTrackState("A", 30f), 100);
            follower.Clear();
            Assert.That(follower.TryGetTarget(100.1, out _), Is.False);
            follower.Receive(new MusicTrackState("B", 5f), 200);
            Assert.That(follower.TryGetTarget(200, out var target), Is.True);
            Assert.That(target.TrackName, Is.EqualTo("B"));
        }

        [Test]
        public void Follower_MessagesStopped_PlaysItsOwn()
        {
            var follower = new MusicFollower();
            follower.Receive(new MusicTrackState("A", 30f), 100);
            Assert.That(follower.TryGetTarget(
                100 + MusicFollower.StaleSeconds + 0.1, out _), Is.False);
        }

        [Test]
        public void MusicPlayer_Toggle_TurnsMusicOffAndOn()
        {
            var go = new GameObject("MusicPlayer");
            var player = go.AddComponent<MusicPlayer>();
            player.Toggle();
            Assert.That(MusicStore.IsOn, Is.False);
            player.Toggle();
            Assert.That(MusicStore.IsOn, Is.True);
            Object.DestroyImmediate(go);
        }
    }
}
