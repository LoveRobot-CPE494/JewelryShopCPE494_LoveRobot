using JewelryShop.Core;
using NUnit.Framework;

namespace JewelryShop.Tests
{
    [TestFixture]
    public class ClickWalkTests
    {
        private static readonly (float X, float Z)[] s_path =
            { (0f, 0f), (4f, 0f), (4f, 4f) };

        [Test]
        public void NewWalk_IsNotWalking_AndSteersNowhere()
        {
            var walk = new ClickWalk(0.2f);
            Assert.That(walk.IsWalking, Is.False);
            Assert.That(walk.Steer(0f, 0f), Is.EqualTo((0f, 0f)));
        }

        [Test]
        public void Steer_HeadsForTheNextCorner_AsAUnitVector()
        {
            var walk = new ClickWalk(0.2f);
            walk.Start(s_path);

            var (x, z) = walk.Steer(0f, 0f); // standing on corner 0, the start
            Assert.That(x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(z, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void Steer_AdvancesPastAReachedCorner()
        {
            var walk = new ClickWalk(0.2f);
            walk.Start(s_path);
            walk.Steer(0f, 0f);

            var (x, z) = walk.Steer(4f, 0.1f); // within 0.2 m of corner 1
            Assert.That(x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(z, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(walk.IsWalking, Is.True);
        }

        [Test]
        public void Steer_AtTheLastCorner_Arrives()
        {
            var walk = new ClickWalk(0.2f);
            walk.Start(s_path);
            walk.Steer(0f, 0f);
            walk.Steer(4f, 0f);

            Assert.That(walk.Steer(4f, 3.9f), Is.EqualTo((0f, 0f)));
            Assert.That(walk.IsWalking, Is.False);
        }

        [Test]
        public void Cancel_StopsTheWalk()
        {
            var walk = new ClickWalk(0.2f);
            walk.Start(s_path);
            walk.Cancel();

            Assert.That(walk.IsWalking, Is.False);
            Assert.That(walk.Steer(1f, 0f), Is.EqualTo((0f, 0f)));
        }

        [Test]
        public void Start_WithNoCorners_DoesNotWalk()
        {
            var walk = new ClickWalk(0.2f);
            walk.Start(new (float X, float Z)[0]);
            Assert.That(walk.IsWalking, Is.False);
        }

        [Test]
        public void TryGetDestination_WhileWalking_IsTheLastCorner()
        {
            var walk = new ClickWalk(0.2f);
            walk.Start(s_path);

            Assert.That(walk.TryGetDestination(out var destination), Is.True);
            Assert.That(destination, Is.EqualTo((4f, 4f)));
        }

        [Test]
        public void TryGetDestination_AfterACornerIsReached_IsStillTheLastCorner()
        {
            var walk = new ClickWalk(0.2f);
            walk.Start(s_path);
            walk.Steer(4f, 0f);

            Assert.That(walk.TryGetDestination(out var destination), Is.True);
            Assert.That(destination, Is.EqualTo((4f, 4f)));
        }

        [Test]
        public void TryGetDestination_AfterANewStart_IsTheNewLastCorner()
        {
            var walk = new ClickWalk(0.2f);
            walk.Start(s_path);
            walk.Start(new[] { (0f, 0f), (1f, 2f) });

            Assert.That(walk.TryGetDestination(out var destination), Is.True);
            Assert.That(destination, Is.EqualTo((1f, 2f)));
        }

        [Test]
        public void TryGetDestination_NotWalking_HasNone()
        {
            var walk = new ClickWalk(0.2f);
            Assert.That(walk.TryGetDestination(out _), Is.False); // never started

            walk.Start(new (float X, float Z)[0]);
            Assert.That(walk.TryGetDestination(out _), Is.False); // empty path

            walk.Start(s_path);
            walk.Cancel();
            Assert.That(walk.TryGetDestination(out _), Is.False); // cancelled

            walk.Start(s_path);
            walk.Steer(0f, 0f);
            walk.Steer(4f, 0f);
            walk.Steer(4f, 3.9f);
            Assert.That(walk.TryGetDestination(out _), Is.False); // arrived
        }

        [Test]
        public void StatusText_NamesTheMode()
        {
            Assert.That(ClickWalk.StatusText(true), Is.EqualTo("Movement: Click-to-walk"));
            Assert.That(ClickWalk.StatusText(false), Is.EqualTo("Movement: WASD"));
        }
    }
}
