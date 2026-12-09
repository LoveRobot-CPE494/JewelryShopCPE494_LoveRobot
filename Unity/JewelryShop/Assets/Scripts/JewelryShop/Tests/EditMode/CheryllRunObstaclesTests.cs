using System.Collections.Generic;
using System.Linq;
using JewelryShop.Core;
using JewelryShop.Editor;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace JewelryShop.Tests
{
    // #527: Cheryll's run goes around floor decor. Reads the real StaffConsole scene, so it is red
    // until "JewelryShop > Staff Console > Add Decor Colliders And Rebake NavMesh" has run and the
    // scene is saved.
    [TestFixture]
    public class CheryllRunObstaclesTests
    {
        private const float Radius = 0.35f;

        [Test]
        public void SplitParts_TwoSeparateQuads_GivesTwoParts()
        {
            var mesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 1),
                    new Vector3(5, 0, 0), new Vector3(6, 0, 0), new Vector3(5, 0, 1),
                },
                triangles = new[] { 0, 2, 1, 3, 5, 4 },
            };
            var parts = DecorColliders.SplitParts(mesh);
            Object.DestroyImmediate(mesh);
            Assert.That(parts.Select(p => p.min.x), Is.EquivalentTo(new[] { 0f, 5f }));
        }

        [Test]
        public void Radii_AreThirtyFiveCentimeters()
        {
            Assert.That(MovementSettings.Defaults.CapsuleRadiusMeters, Is.EqualTo(Radius));
            Assert.That(NavMesh.GetSettingsByID(0).agentRadius, Is.EqualTo(Radius).Within(1e-4f));
            InScene(scene =>
            {
                Assert.That(DecorColliders.TryFindSurface(scene, out var surface), Is.True);
                Assert.That(surface.agentTypeID, Is.EqualTo(0), "surface must bake with agent type 0");
                var controller = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<CharacterController>(true))
                    .Single(c => c.GetComponent("StaffConsoleMovement") != null);
                Assert.That(controller.radius, Is.EqualTo(Radius).Within(1e-4f));
            });
        }

        [TestCase("Sofa_Teal")]
        [TestCase("Vase_Blue")]
        [TestCase("Garden_Soil")]
        public void Decor_HasANonTriggerBoxChild(string decor)
        {
            InScene(scene => Assert.That(NewBoxes(scene).Count(b => b.transform.parent.name == decor),
                Is.GreaterThan(0), $"no {DecorColliders.BoxPrefix}* box under {decor}"));
        }

        [Test]
        public void Pergola_HasFourNonTriggerPostBoxes()
        {
            // The shop prefab already carries "Pergola_Post_N Collider"; a new box counts too.
            InScene(scene => Assert.That(AllBoxes(scene).Count(b => !b.isTrigger
                && b.name.StartsWith("Pergola_Post_")), Is.GreaterThanOrEqualTo(4)));
        }

        [Test]
        public void Route_RoomPointToServingSpotAndBack_IsCompleteAndClearOfNewBoxes()
        {
            InScene(scene =>
            {
                var room = Find(scene, "Cheryll Room Point").position;
                var serving = Find(scene, "Serving Spot").position;
                var boxes = NewBoxes(scene).ToList();
                Assert.That(boxes, Is.Not.Empty, "run the decor collider menu item first");

                foreach (var (from, to, label) in new[]
                    { (room, serving, "there"), (serving, room, "back") })
                {
                    var corners = Route(from, to, label);
                    for (var i = 0; i < corners.Length; i++)
                        foreach (var box in boxes)
                        {
                            var end = corners[Mathf.Min(i + 1, corners.Length - 1)];
                            Assert.That(Enters(box, corners[i], end), Is.False,
                                $"route {label} enters {box.transform.parent.name}/{box.name}");
                        }
                }
            });
        }

        // The runtime snaps both ends to the NavMesh within 1 m (StaffConsoleMovement).
        private static Vector3[] Route(Vector3 from, Vector3 to, string label)
        {
            Assert.That(NavMesh.SamplePosition(from, out var a, 1f, NavMesh.AllAreas), Is.True,
                $"{label}: start is off the NavMesh");
            Assert.That(NavMesh.SamplePosition(to, out var b, 1f, NavMesh.AllAreas), Is.True,
                $"{label}: end is off the NavMesh");
            var path = new NavMeshPath();
            NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
            Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), $"route {label}");
            return path.corners;
        }

        // Segment a-b against the box, along the floor (height ignored: the box is an obstacle).
        private static bool Enters(BoxCollider box, Vector3 a, Vector3 b)
        {
            var t = box.transform;
            var la = t.InverseTransformPoint(a);
            var lb = t.InverseTransformPoint(b);
            la.y = lb.y = box.center.y;
            var bounds = new Bounds(box.center, box.size);
            if (bounds.Contains(la) || bounds.Contains(lb)) return true;
            var length = (lb - la).magnitude;
            return length > 1e-6f && bounds.IntersectRay(new Ray(la, lb - la), out var d) && d <= length;
        }

        private static IEnumerable<BoxCollider> AllBoxes(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<BoxCollider>(true));

        private static IEnumerable<BoxCollider> NewBoxes(Scene scene) => AllBoxes(scene)
            .Where(b => !b.isTrigger && b.name.StartsWith(DecorColliders.BoxPrefix));

        private static Transform Find(Scene scene, string name) => scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == name);

        private static void InScene(System.Action<Scene> check)
        {
            var open = SceneManager.GetSceneByPath(DecorColliders.ScenePath);
            var wasOpen = open.isLoaded; // the Editor may have it open: leave it so
            var scene = wasOpen ? open
                : EditorSceneManager.OpenScene(DecorColliders.ScenePath, OpenSceneMode.Additive);
            try { check(scene); }
            finally { if (!wasOpen) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
