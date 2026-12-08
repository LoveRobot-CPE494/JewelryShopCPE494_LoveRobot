using System.Runtime.InteropServices;
using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class CustomerPoseTests
    {
        [Test]
        public void Step_FirstSample_SnapsToIt()
        {
            var smoother = new CustomerPoseSmoother();
            var result = smoother.Step(2f, 1.6f, 3f, 90f, 0.016f);
            Assert.That(result.X, Is.EqualTo(2f));
            Assert.That(result.Z, Is.EqualTo(3f));
            Assert.That(result.YawDegrees, Is.EqualTo(90f));
        }

        [Test]
        public void Step_SmallMove_SmoothsWithoutSnapping()
        {
            var smoother = new CustomerPoseSmoother();
            smoother.Step(0f, 0f, 0f, 0f, 0.016f);
            var result = smoother.Step(0.5f, 0f, 0f, 0f, 0.016f);
            Assert.That(result.X, Is.GreaterThan(0f).And.LessThan(0.5f));
        }

        [Test]
        public void Step_JumpAboveThreshold_SnapsWithNoSmoothing()
        {
            var smoother = new CustomerPoseSmoother();
            smoother.Step(0f, 0f, 0f, 0f, 0.016f);
            var jump = CustomerPoseSmoother.TeleportSnapMeters + 0.5f;
            var result = smoother.Step(jump, 0f, 0f, 45f, 0.016f);
            Assert.That(result.X, Is.EqualTo(jump));
            Assert.That(result.YawDegrees, Is.EqualTo(45f));
        }

        [Test]
        public void Step_ShortTeleport_SnapsOnceAndClearsGait()
        {
            const float deltaSeconds = 0.02f;
            var smoother = new CustomerPoseSmoother();
            var gait = new CustomerGait(1f);
            gait.Step(smoother.Step(0f, 0f, 0f, 0f, deltaSeconds), deltaSeconds);
            for (var frame = 1; frame <= 40; frame++)
                gait.Step(smoother.Step(0f, 0f, frame * deltaSeconds, 0f, deltaSeconds),
                    deltaSeconds);
            Assert.That(gait.Step(smoother.Step(0f, 0f, 0.82f, 0f, deltaSeconds),
                deltaSeconds).IsMoving, Is.True);

            var arrival = smoother.Step(0f, 0f, 1.1f, 45f, deltaSeconds, resetSequence: 1);
            Assert.That(arrival.IsSnap, Is.True);
            Assert.That(arrival.Z, Is.EqualTo(1.1f));
            Assert.That(arrival.YawDegrees, Is.EqualTo(45f));
            Assert.That(gait.Step(arrival, deltaSeconds).IsMoving, Is.False);

            var next = smoother.Step(0f, 0f, 1.1f, 45f, deltaSeconds, resetSequence: 1);
            Assert.That(next.IsSnap, Is.False);
            Assert.That(gait.Step(next, deltaSeconds).IsMoving, Is.False);
        }

        [Test]
        public void Step_YawAcrossWrap_TurnsTheShortWay()
        {
            var smoother = new CustomerPoseSmoother();
            smoother.Step(0f, 0f, 0f, 350f, 0.016f);
            var result = smoother.Step(0f, 0f, 0f, 10f, 0.016f);
            // Short way is +20 deg through 360, so the result sits just past 350, not near 180.
            var delta = CustomerPoseSmoother.ShortestDeltaDegrees(350f, result.YawDegrees);
            Assert.That(delta, Is.GreaterThan(0f).And.LessThan(20f));
        }

        [Test]
        public void Step_YawKeepsTurningPastTwoFullTurns_NeverSpinsTheLongWay()
        {
            var smoother = new CustomerPoseSmoother();
            var target = 0f;
            var previous = smoother.Step(0f, 0f, 0f, 0f, 0.016f).YawDegrees;
            for (var i = 0; i < 400; i++)
            {
                target = (target + 5f) % 360f; // the Customer keeps turning the same way
                var yaw = smoother.Step(0f, 0f, 0f, target, 0.016f).YawDegrees;
                Assert.That(yaw, Is.InRange(0f, 360f));
                Assert.That(CustomerPoseSmoother.ShortestDeltaDegrees(previous, yaw),
                    Is.GreaterThanOrEqualTo(0f).And.LessThan(10f), $"step {i}");
                previous = yaw;
            }
        }

        [Test]
        public void Step_HeightJumpAlone_DoesNotSnap()
        {
            var smoother = new CustomerPoseSmoother();
            smoother.Step(0f, 0f, 0f, 0f, 0.016f);
            var result = smoother.Step(0f, CustomerPoseSmoother.TeleportSnapMeters + 1f, 0f, 0f, 0.016f);
            Assert.That(result.Y, Is.LessThan(CustomerPoseSmoother.TeleportSnapMeters + 1f));
        }

        [Test]
        public void Reset_NextSampleSnaps()
        {
            var smoother = new CustomerPoseSmoother();
            smoother.Step(0f, 0f, 0f, 0f, 0.016f);
            smoother.Reset();
            Assert.That(smoother.Step(0.1f, 0f, 0f, 0f, 0.016f).X, Is.EqualTo(0.1f));
        }

        [Test]
        public void GemCode_RoundTripsEveryGem_AndNoneIsEmpty()
        {
            foreach (GemCut cut in System.Enum.GetValues(typeof(GemCut)))
            foreach (GemColor color in System.Enum.GetValues(typeof(GemColor)))
            {
                var key = new GemKey(cut, color);
                Assert.That(GemKeyCode.TryDecode(GemKeyCode.Encode(key), out var back), Is.True);
                Assert.That(back, Is.EqualTo(key));
            }
            Assert.That(GemKeyCode.TryDecode(GemKeyCode.None, out _), Is.False);
            Assert.That(GemKeyCode.TryDecode(200, out _), Is.False);
        }

        [Test]
        public void HasChanged_BelowEpsilonIsQuiet_AboveOrGemChangeIsNot()
        {
            var a = new CustomerPose
            {
                GemCode = GemKeyCode.None, HeadYawDegrees = 359.9f,
                RightGrip = new CustomerTrackedPose { IsTracked = true, RotationY = 0.5f },
            };
            var b = a;
            b.RightGrip.X = 0.002f;           // 2 mm of headset jitter
            b.HeadYawDegrees = 0.1f;    // 0.2 deg across the wrap
            b.RightGrip.RotationW = 0.001f;
            Assert.That(b.HasChanged(a), Is.False);
            b.RightGrip.X = 0.02f;
            Assert.That(b.HasChanged(a), Is.True);
            var c = a;
            c.HeadYawDegrees = 2f;
            Assert.That(c.HasChanged(a), Is.True);
            var d = a;
            d.RightGrip.RotationW = 0.01f;
            Assert.That(d.HasChanged(a), Is.True);
            var e = a;
            e.GemCode = 3;
            Assert.That(e.HasChanged(a), Is.True);
        }

        [Test]
        public void HasChanged_SameGemPickedUpWithOtherHand_Sends()
        {
            var right = new CustomerPose { GemCode = 3, GemHand = CustomerHand.Right };
            var left = right;
            left.GemHand = CustomerHand.Left;

            Assert.That(left.HasChanged(right), Is.True);
            Assert.That(left.HasChanged(left), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void HasChanged_OneTrackingPointLosesOrRegainsTracking_Sends(int point)
        {
            var tracked = new CustomerTrackedPose { IsTracked = true, RotationW = 1f };
            var before = new CustomerPose { Head = tracked, LeftGrip = tracked, RightGrip = tracked };
            var after = before;
            switch (point)
            {
                case 0: after.Head.IsTracked = false; break;
                case 1: after.LeftGrip.IsTracked = false; break;
                case 2: after.RightGrip.IsTracked = false; break;
            }

            Assert.That(after.HasChanged(before), Is.True);
            Assert.That(before.HasChanged(after), Is.True);
        }

        [Test]
        public void HasChanged_LooksDownOrMovesLeftGripWithoutMovingBody_Sends()
        {
            var tracked = new CustomerTrackedPose { IsTracked = true, RotationW = 1f };
            var before = new CustomerPose { Head = tracked, LeftGrip = tracked, RightGrip = tracked };
            var lookingDown = before;
            lookingDown.Head.RotationX = 0.5f;
            lookingDown.Head.RotationW = 0.866f;
            var leftGripMoved = before;
            leftGripMoved.LeftGrip.Z = 0.03f;

            Assert.That(lookingDown.HasChanged(before), Is.True);
            Assert.That(leftGripMoved.HasChanged(before), Is.True);
        }

        [Test]
        public void HasChanged_UntrackedGripNoiseAndQuaternionSignFlip_StayQuiet()
        {
            var before = new CustomerPose
            {
                Head = new CustomerTrackedPose { IsTracked = true, RotationW = 1f },
            };
            var after = before;
            after.Head.RotationW = -1f;
            after.LeftGrip.X = 8f;

            Assert.That(after.HasChanged(before), Is.False);
        }

        [Test]
        public void HasChanged_ResetSequenceChanged_SendsEvenWhenPositionMatches()
        {
            var previous = new CustomerPose { ResetSequence = 65535 };
            var current = new CustomerPose { ResetSequence = 0 };

            Assert.That(current.HasChanged(previous), Is.True);
            Assert.That(current.HasChanged(current), Is.False);
        }

        [Test]
        public void HasChanged_AirborneFlagChanged_Sends()
        {
            var ground = new CustomerPose();
            var air = new CustomerPose { IsAirborne = true };
            Assert.That(air.HasChanged(ground), Is.True);
            Assert.That(air.HasChanged(air), Is.False);
        }

        [Test]
        public void HasChanged_PaymentCard_JitterIsQuiet_MoveOrFlagChangeIsNot()
        {
            var a = new CustomerPose { IsCardOut = true, CardX = 1f, CardY = 0.8f, CardZ = 2f };
            var jitter = a;
            jitter.CardY += 0.002f;
            Assert.That(jitter.HasChanged(a), Is.False);
            var moved = a;
            moved.CardZ += 0.02f;
            Assert.That(moved.HasChanged(a), Is.True);
            var pocketed = a;
            pocketed.IsCardOut = false;
            Assert.That(pocketed.HasChanged(a), Is.True);
        }

        [Test]
        public void HasChanged_PaymentCardRotation_JitterIsQuiet_TurnIsNot()
        {
            var a = new CustomerPose { IsCardOut = true, CardRotW = 1f };
            var jitter = a;
            jitter.CardRotY = 0.001f;   // about 0.1 deg
            Assert.That(jitter.HasChanged(a), Is.False);
            var turned = a;
            turned.CardRotY = 0.05f;    // about 6 deg
            Assert.That(turned.HasChanged(a), Is.True);
        }

        [Test]
        public void CustomerPose_CopiedAsRawBytes_KeepsTrackedPointsGemAndPaymentCard()
        {
            // The link copies the struct byte for byte (INetworkSerializeByMemcpy).
            var pose = new CustomerPose
            {
                IsCardOut = true, CardX = 1f, CardRotX = 0.1f, CardRotY = 0.2f, CardRotZ = 0.3f,
                CardRotW = 0.927f, ResetSequence = 89, IsAirborne = true,
                BodyX = 11f, BodyZ = 2f, GemCode = 8, GemHand = CustomerHand.Left,
                Head = new CustomerTrackedPose { Y = 1.6f, IsTracked = true, RotationW = 1f },
                LeftGrip = new CustomerTrackedPose { X = 10.8f, IsTracked = true, RotationW = 1f },
            };
            var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref pose, 1)).ToArray();
            var back = MemoryMarshal.Read<CustomerPose>(bytes);
            Assert.That(back.Head.Y, Is.EqualTo(1.6f));
            Assert.That(back.Head.IsTracked, Is.True);
            Assert.That(back.LeftGrip.X, Is.EqualTo(10.8f));
            Assert.That(back.LeftGrip.IsTracked, Is.True);
            Assert.That(back.RightGrip.IsTracked, Is.False);
            Assert.That(back.BodyX, Is.EqualTo(11f));
            Assert.That(back.GemHand, Is.EqualTo(CustomerHand.Left));
            Assert.That(back.GemCode, Is.EqualTo(8));
            Assert.That(back.CardRotX, Is.EqualTo(0.1f));
            Assert.That(back.CardRotY, Is.EqualTo(0.2f));
            Assert.That(back.CardRotZ, Is.EqualTo(0.3f));
            Assert.That(back.CardRotW, Is.EqualTo(0.927f));
            Assert.That(back.ResetSequence, Is.EqualTo(89));
            Assert.That(back.IsAirborne, Is.True);
            Assert.That(back.HasChanged(pose), Is.False);
        }

        [Test]
        public void Mailbox_PublishThenClear_ReadsAvailableThenNot()
        {
            var box = new CustomerPoseMailbox();
            Assert.That(box.IsAvailable, Is.False);
            box.Publish(new CustomerPose { BodyX = 4f });
            Assert.That(box.IsAvailable, Is.True);
            Assert.That(box.Latest.BodyX, Is.EqualTo(4f));
            box.Clear();
            Assert.That(box.IsAvailable, Is.False);
        }

        [Test]
        public void Publish_FirstPoseAfterHeldCallReconnect_StartsNewPlacement()
        {
            var box = new CustomerPoseMailbox();
            box.Publish(new CustomerPose { BodyX = 4f, ResetSequence = 1 });
            var originalVersion = box.StreamVersion;
            box.ClearUnlessLinkedOrHeld(isLinked: false, isHeld: true);
            Assert.That(box.IsAvailable, Is.True);
            Assert.That(box.StreamVersion, Is.EqualTo(originalVersion));

            var first = new CustomerPose { BodyX = 4.2f, ResetSequence = 1 };
            box.Publish(first, startsNewStream: true);
            Assert.That(box.StreamVersion, Is.Not.EqualTo(originalVersion));
            Assert.That(box.Latest.BodyX, Is.EqualTo(4.2f));
            var reconnectedVersion = box.StreamVersion;
            box.Publish(first);
            Assert.That(box.StreamVersion, Is.EqualTo(reconnectedVersion));
        }

        [TestCase(true, false, true)]   // linked: keep
        [TestCase(false, true, true)]   // dropped but Staff Call held: keep the last pose
        [TestCase(false, false, false)] // dropped and not held: drop it
        public void Mailbox_ClearUnlessLinkedOrHeld_KeepsPoseOnlyWhenLinkedOrHeld(
            bool isLinked, bool isHeld, bool expectedAvailable)
        {
            var box = new CustomerPoseMailbox();
            box.Publish(new CustomerPose { BodyX = 4f });

            box.ClearUnlessLinkedOrHeld(isLinked, isHeld);

            Assert.That(box.IsAvailable, Is.EqualTo(expectedAvailable));
        }
    }
}
