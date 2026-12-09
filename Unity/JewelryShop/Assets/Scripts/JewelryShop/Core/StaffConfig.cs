using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>Clamping shared by the Staff Config settings.</summary>
    internal static class ConfigRule
    {
        internal static float Clamp(string name, float value, float min, float max,
            float fallback, List<string> warnings)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                warnings.Add($"{name} is not a number; using {fallback}.");
                return fallback;
            }

            var clamped = Math.Min(max, Math.Max(min, value));
            if (clamped != value)
                warnings.Add($"{name} {value} is outside {min}..{max}; using {clamped}.");
            return clamped;
        }

        /// <summary>Like Clamp, but 0 (unset in an older asset) means the default.</summary>
        internal static float ClampUnsetToDefault(string name, float value, float min, float max,
            float fallback, List<string> warnings)
        {
            if (value != 0f)
                return Clamp(name, value, min, max, fallback, warnings);
            warnings.Add($"{name} is 0 (unset); using {fallback}.");
            return fallback;
        }

        /// <summary>Like Clamp, but an out-of-range value falls back to the default.</summary>
        internal static float DefaultIfOutside(string name, float value, float min, float max,
            float fallback, List<string> warnings)
        {
            if (value >= min && value <= max)
                return value;
            warnings.Add($"{name} {value} is outside {min}..{max}; using {fallback}.");
            return fallback;
        }
    }

    /// <summary>Staff Avatar movement tuning. Defaults equal the pre-config behaviour.</summary>
    [Serializable]
    public struct MovementSettings
    {
        public float WalkSpeedMetersPerSecond;
        /// <summary>Target ground speed while Shift and movement are held.</summary>
        public float RunSpeedMetersPerSecond;
        /// <summary>Time for the ground gait to blend all the way from walk to run.</summary>
        public float RunBlendSeconds;
        /// <summary>Running clip playback multiplier at full run speed.</summary>
        public float RunPlaybackRate;
        public float AccelerationMetersPerSecondSquared;
        public float TurnDegreesPerSecond;
        public float GravityMetersPerSecondSquared;
        // The jump uses the same gravity as falling off a ledge.
        public float JumpHeightMeters;
        public float JumpTakeoffDelaySeconds;
        /// <summary>Share of walk acceleration kept in the air (0..1); no air speed cap.</summary>
        public float AirControl;
        public float StepHeightMeters;
        public float SlopeLimitDegrees;
        public float CapsuleRadiusMeters;
        public float CapsuleHeightMeters;
        public float KillPlaneYMeters;
        /// <summary>How near the Rest Seat the Sit key still sends Cheryll to it.</summary>
        public float RestSeatRangeMeters;
        /// <summary>How far in front of the Rest Seat Point she stands, before sitting and
        /// after standing up: far enough that the capsule clears the bench.</summary>
        public float RestSeatStandOffMeters;

        public static MovementSettings Defaults => new MovementSettings
        {
            WalkSpeedMetersPerSecond = 1f,
            RunSpeedMetersPerSecond = 2.4f,
            RunBlendSeconds = 0.16f,
            RunPlaybackRate = 1f,
            AccelerationMetersPerSecondSquared = 8f,
            TurnDegreesPerSecond = 540f,
            GravityMetersPerSecondSquared = 9.81f,
            JumpHeightMeters = 0.5f,
            JumpTakeoffDelaySeconds = 0.14f,
            AirControl = 0.7f,
            StepHeightMeters = 0.3f,
            SlopeLimitDegrees = 45f,
            CapsuleRadiusMeters = 0.35f,
            CapsuleHeightMeters = 1.7f,
            KillPlaneYMeters = -10f,
            RestSeatRangeMeters = 4f,
            RestSeatStandOffMeters = 0.5f,
        };

        /// <summary>A clamped copy; each change is described in <paramref name="warnings"/>.</summary>
        public MovementSettings Validated(List<string> warnings)
        {
            var d = Defaults;
            var walkSpeedMetersPerSecond = ConfigRule.Clamp(nameof(WalkSpeedMetersPerSecond),
                WalkSpeedMetersPerSecond, 0f, 10f, d.WalkSpeedMetersPerSecond, warnings);
            var minimumRunSpeedMetersPerSecond = walkSpeedMetersPerSecond + 0.1f;
            var defaultRunSpeedMetersPerSecond = Math.Max(d.RunSpeedMetersPerSecond,
                minimumRunSpeedMetersPerSecond);
            return new MovementSettings
            {
                WalkSpeedMetersPerSecond = walkSpeedMetersPerSecond,
                RunSpeedMetersPerSecond = ClampRunSetting(nameof(RunSpeedMetersPerSecond),
                    RunSpeedMetersPerSecond, minimumRunSpeedMetersPerSecond, 15f,
                    defaultRunSpeedMetersPerSecond, warnings),
                RunBlendSeconds = ClampRunSetting(nameof(RunBlendSeconds), RunBlendSeconds,
                    0.01f, 2f, d.RunBlendSeconds, warnings),
                RunPlaybackRate = ClampRunSetting(nameof(RunPlaybackRate), RunPlaybackRate,
                    0.1f, 3f, d.RunPlaybackRate, warnings),
                AccelerationMetersPerSecondSquared = ConfigRule.Clamp(
                    nameof(AccelerationMetersPerSecondSquared),
                    AccelerationMetersPerSecondSquared, 0.1f, 100f,
                    d.AccelerationMetersPerSecondSquared, warnings),
                TurnDegreesPerSecond = ConfigRule.Clamp(nameof(TurnDegreesPerSecond),
                    TurnDegreesPerSecond, 1f, 1440f, d.TurnDegreesPerSecond, warnings),
                GravityMetersPerSecondSquared = ConfigRule.Clamp(
                    nameof(GravityMetersPerSecondSquared),
                    GravityMetersPerSecondSquared, 0f, 50f,
                    d.GravityMetersPerSecondSquared, warnings),
                JumpHeightMeters = ConfigRule.Clamp(nameof(JumpHeightMeters),
                    JumpHeightMeters, 0f, 3f, d.JumpHeightMeters, warnings),
                JumpTakeoffDelaySeconds = ConfigRule.Clamp(nameof(JumpTakeoffDelaySeconds),
                    JumpTakeoffDelaySeconds, 0f, 2f, d.JumpTakeoffDelaySeconds, warnings),
                AirControl = ConfigRule.Clamp(nameof(AirControl),
                    AirControl, 0f, 1f, d.AirControl, warnings),
                StepHeightMeters = ConfigRule.Clamp(nameof(StepHeightMeters),
                    StepHeightMeters, 0f, 1f, d.StepHeightMeters, warnings),
                SlopeLimitDegrees = ConfigRule.Clamp(nameof(SlopeLimitDegrees),
                    SlopeLimitDegrees, 0f, 89f, d.SlopeLimitDegrees, warnings),
                CapsuleRadiusMeters = ConfigRule.Clamp(nameof(CapsuleRadiusMeters),
                    CapsuleRadiusMeters, 0.05f, 2f, d.CapsuleRadiusMeters, warnings),
                CapsuleHeightMeters = ConfigRule.Clamp(nameof(CapsuleHeightMeters),
                    CapsuleHeightMeters, 0.1f, 4f, d.CapsuleHeightMeters, warnings),
                KillPlaneYMeters = ConfigRule.Clamp(nameof(KillPlaneYMeters),
                    KillPlaneYMeters, -1000f, 1000f, d.KillPlaneYMeters, warnings),
                // 0 is what an asset saved before the Rest Seat reads: default, no warning.
                RestSeatRangeMeters = RestSeatRangeMeters == 0f ? d.RestSeatRangeMeters :
                    ConfigRule.Clamp(nameof(RestSeatRangeMeters), RestSeatRangeMeters,
                        0.5f, 50f, d.RestSeatRangeMeters, warnings),
                RestSeatStandOffMeters = RestSeatStandOffMeters == 0f ? d.RestSeatStandOffMeters :
                    ConfigRule.Clamp(nameof(RestSeatStandOffMeters), RestSeatStandOffMeters,
                        0.1f, 2f, d.RestSeatStandOffMeters, warnings),
            };
        }

        /// <summary>Run weight and playback target for the actual ground speed.</summary>
        public (float Weight, float PlaybackRate) RunGait(float groundSpeedMetersPerSecond)
        {
            var runFraction = (groundSpeedMetersPerSecond - WalkSpeedMetersPerSecond) /
                (RunSpeedMetersPerSecond - WalkSpeedMetersPerSecond);
            var playbackFraction = groundSpeedMetersPerSecond / RunSpeedMetersPerSecond;
            return (Math.Min(1f, Math.Max(0f, runFraction)),
                Math.Min(1f, Math.Max(0f, playbackFraction)) * RunPlaybackRate);
        }

        private static float ClampRunSetting(string name, float value, float min, float max,
            float fallback, List<string> warnings)
        {
            // An older serialized asset has zero in each missing run field.
            return value == 0f ? ConfigRule.DefaultIfOutside(name, value, min, max, fallback,
                warnings) : ConfigRule.Clamp(name, value, min, max, fallback, warnings);
        }
    }

    /// <summary>Staff Console camera tuning. Defaults equal the pre-config behaviour.</summary>
    [Serializable]
    public struct CameraSettings
    {
        /// <summary>Physics layer of walls and ceilings, the only camera blockers.</summary>
        public const int CameraBlockingLayer = 6;

        // The safe bounds of any configured zoom distance; keeps the camera out of her head.
        private const float MinZoomMeters = 0.5f;
        private const float MaxZoomMeters = 10f;

        // No [FormerlySerializedAs("PivotHeightMeters")]: Core has no UnityEngine, and the old
        // value (0.9, mid-body) must not become the eye height; 0 reads as unset and defaults.
        /// <summary>Camera height above the feet: third-person pivot, first-person eye.</summary>
        public float EyeHeightMeters;
        public float LookDegreesPerPixel;
        public float MinPitchDegrees;
        public float MaxPitchDegrees;
        public float CollisionRadiusMeters;
        public int CollisionLayerMask;
        /// <summary>How fast the camera eases back out after a wall stops blocking it.</summary>
        public float CollisionRelaxMetersPerSecond;
        /// <summary>Clearance at which a wall fully raises the third-person camera.</summary>
        public float FirstPersonThresholdMeters;
        /// <summary>First-person camera shift forward of the eye.</summary>
        public float FirstPersonForwardMeters;
        /// <summary>Furthest first-person look-down, so the neck opening stays hidden.</summary>
        public float FirstPersonMaxLookDownDegrees;
        /// <summary>Highest the wall-lifted camera rises above the eye pivot.</summary>
        public float LiftHeightMeters;
        /// <summary>Gap kept between the lifted camera and the ceiling.</summary>
        public float CeilingMarginMeters;
        /// <summary>The lifted camera aims at the floor this far ahead of Cheryll.</summary>
        public float AimAheadMeters;
        /// <summary>Shallowest look-down while lifted.</summary>
        public float LiftedMinPitchDegrees;
        /// <summary>Steepest look-down while lifted; always wins, so the view is never straight down.</summary>
        public float LiftedMaxPitchDegrees;
        /// <summary>Field of view added at full lift; 0 keeps it fixed.</summary>
        public float FovBoostDegrees;
        /// <summary>Under this much room above the pivot a squeeze goes first person.</summary>
        public float MinHeadroomMeters;
        /// <summary>
        /// A lifted camera closer than this to her eye pivot would sit inside her head and hair, so
        /// the view goes first person instead; 0 turns the check off.
        /// </summary>
        public float HeadClearMeters;
        /// <summary>Shoulder Views: sideways distance from the eye pivot, mirrored.</summary>
        public float ShoulderSideMeters;
        /// <summary>Third Person: closest wheel zoom, radius from the eye pivot.</summary>
        public float ThirdPersonMinMeters;
        /// <summary>Third Person: widest wheel zoom.</summary>
        public float ThirdPersonMaxMeters;
        /// <summary>Third Person: the distance a fresh scene starts at, kept inside Min..Max.</summary>
        public float ThirdPersonStartMeters;
        /// <summary>Shoulder Views: closest wheel zoom, distance behind the eye pivot.</summary>
        public float ShoulderBackMinMeters;
        /// <summary>Shoulder Views: widest wheel zoom, and where a fresh scene starts.</summary>
        public float ShoulderBackMaxMeters;
        /// <summary>Distance one wheel notch moves the camera.</summary>
        public float ZoomStepMeters;
        /// <summary>Shoulder Views: height above the eye pivot; 0 is valid.</summary>
        public float ShoulderHeightMeters;

        public static CameraSettings Defaults => new CameraSettings
        {
            EyeHeightMeters = 1.6f,
            LookDegreesPerPixel = 0.15f,
            MinPitchDegrees = -20f,
            MaxPitchDegrees = 25f,
            CollisionRadiusMeters = 0.2f,
            CollisionLayerMask = 1 << CameraBlockingLayer,
            CollisionRelaxMetersPerSecond = 6f,
            FirstPersonThresholdMeters = 0.6f,
            FirstPersonForwardMeters = 0.1f,
            FirstPersonMaxLookDownDegrees = 20f,
            LiftHeightMeters = 1.15f,
            CeilingMarginMeters = 0.25f,
            AimAheadMeters = 1.5f,
            LiftedMinPitchDegrees = 20f,
            LiftedMaxPitchDegrees = 60f,
            FovBoostDegrees = 15f,
            MinHeadroomMeters = 0.3f,
            HeadClearMeters = 0.45f,
            ShoulderSideMeters = 0.45f,
            ThirdPersonMinMeters = 1.2f,
            ThirdPersonMaxMeters = 2.5f,
            ThirdPersonStartMeters = 2.5f,
            ShoulderBackMinMeters = 0.9f,
            ShoulderBackMaxMeters = 1.5f,
            ZoomStepMeters = 0.1f,
            ShoulderHeightMeters = 0f,
        };

        /// <summary>A clamped copy; each change is described in <paramref name="warnings"/>.</summary>
        public CameraSettings Validated(List<string> warnings)
        {
            var d = Defaults;
            var min = ConfigRule.Clamp(nameof(MinPitchDegrees),
                MinPitchDegrees, -89f, 89f, d.MinPitchDegrees, warnings);
            var max = ConfigRule.Clamp(nameof(MaxPitchDegrees),
                MaxPitchDegrees, -89f, 89f, d.MaxPitchDegrees, warnings);
            if (min > max)
            {
                warnings.Add($"MinPitchDegrees {min} is above MaxPitchDegrees {max}; " +
                    "using the default pitch limits.");
                min = d.MinPitchDegrees;
                max = d.MaxPitchDegrees;
            }

            var liftedMin = ConfigRule.DefaultIfOutside(nameof(LiftedMinPitchDegrees),
                LiftedMinPitchDegrees, 1f, 89f, d.LiftedMinPitchDegrees, warnings);
            var liftedMax = ConfigRule.DefaultIfOutside(nameof(LiftedMaxPitchDegrees),
                LiftedMaxPitchDegrees, 1f, 89f, d.LiftedMaxPitchDegrees, warnings);
            if (liftedMin > liftedMax)
            {
                warnings.Add($"LiftedMinPitchDegrees {liftedMin} is above " +
                    $"LiftedMaxPitchDegrees {liftedMax}; using the default lifted pitch limits.");
                liftedMin = d.LiftedMinPitchDegrees;
                liftedMax = d.LiftedMaxPitchDegrees;
            }

            // 0 is what an asset saved before the zoom fields existed reads: warn and default.
            var (thirdMin, thirdMax) = ZoomRange(nameof(ThirdPersonMinMeters),
                ThirdPersonMinMeters, nameof(ThirdPersonMaxMeters), ThirdPersonMaxMeters,
                d.ThirdPersonMinMeters, d.ThirdPersonMaxMeters, warnings);
            var (backMin, backMax) = ZoomRange(nameof(ShoulderBackMinMeters),
                ShoulderBackMinMeters, nameof(ShoulderBackMaxMeters), ShoulderBackMaxMeters,
                d.ShoulderBackMinMeters, d.ShoulderBackMaxMeters, warnings);
            // Unset (0) or nonsense falls back to the default start; then it must sit in the range.
            var thirdStart = ConfigRule.Clamp(nameof(ThirdPersonStartMeters),
                ConfigRule.DefaultIfOutside(nameof(ThirdPersonStartMeters), ThirdPersonStartMeters,
                    MinZoomMeters, MaxZoomMeters, d.ThirdPersonStartMeters, warnings),
                thirdMin, thirdMax, thirdMax, warnings);

            return new CameraSettings
            {
                // 0 is also what an asset saved before the field existed reads: warn and default.
                EyeHeightMeters = ConfigRule.DefaultIfOutside(nameof(EyeHeightMeters),
                    EyeHeightMeters, 0.1f, 3f, d.EyeHeightMeters, warnings),
                LookDegreesPerPixel = ConfigRule.Clamp(nameof(LookDegreesPerPixel),
                    LookDegreesPerPixel, 0f, 5f, d.LookDegreesPerPixel, warnings),
                MinPitchDegrees = min,
                MaxPitchDegrees = max,
                CollisionRadiusMeters = ConfigRule.Clamp(nameof(CollisionRadiusMeters),
                    CollisionRadiusMeters, 0f, 2f, d.CollisionRadiusMeters, warnings),
                CollisionLayerMask = CollisionLayerMask,
                // 0 is what a config saved before this field existed reads back: "unset".
                CollisionRelaxMetersPerSecond = CollisionRelaxMetersPerSecond == 0f ?
                    d.CollisionRelaxMetersPerSecond : ConfigRule.Clamp(
                        nameof(CollisionRelaxMetersPerSecond), CollisionRelaxMetersPerSecond,
                        0.1f, 100f, d.CollisionRelaxMetersPerSecond, warnings),
                FirstPersonThresholdMeters = ConfigRule.DefaultIfOutside(
                    nameof(FirstPersonThresholdMeters), FirstPersonThresholdMeters,
                    0.05f, 5f, d.FirstPersonThresholdMeters, warnings),
                FirstPersonForwardMeters = ConfigRule.Clamp(nameof(FirstPersonForwardMeters),
                    FirstPersonForwardMeters, 0f, 0.5f, d.FirstPersonForwardMeters, warnings),
                FirstPersonMaxLookDownDegrees = ConfigRule.Clamp(
                    nameof(FirstPersonMaxLookDownDegrees), FirstPersonMaxLookDownDegrees,
                    0f, 89f, d.FirstPersonMaxLookDownDegrees, warnings),
                // 0 lift height would be no lift: unset, so it falls back like the eye height.
                LiftHeightMeters = ConfigRule.DefaultIfOutside(nameof(LiftHeightMeters),
                    LiftHeightMeters, 0.1f, 3f, d.LiftHeightMeters, warnings),
                CeilingMarginMeters = ConfigRule.Clamp(nameof(CeilingMarginMeters),
                    CeilingMarginMeters, 0f, 1f, d.CeilingMarginMeters, warnings),
                AimAheadMeters = ConfigRule.Clamp(nameof(AimAheadMeters),
                    AimAheadMeters, 0.1f, 10f, d.AimAheadMeters, warnings),
                LiftedMinPitchDegrees = liftedMin,
                LiftedMaxPitchDegrees = liftedMax,
                FovBoostDegrees = ConfigRule.Clamp(nameof(FovBoostDegrees),
                    FovBoostDegrees, 0f, 60f, d.FovBoostDegrees, warnings),
                MinHeadroomMeters = ConfigRule.Clamp(nameof(MinHeadroomMeters),
                    MinHeadroomMeters, 0f, 2f, d.MinHeadroomMeters, warnings),
                HeadClearMeters = ConfigRule.Clamp(nameof(HeadClearMeters),
                    HeadClearMeters, 0f, 2f, d.HeadClearMeters, warnings),
                // 0 side is what an asset saved before #285 reads: warn and default.
                ShoulderSideMeters = ConfigRule.ClampUnsetToDefault(nameof(ShoulderSideMeters),
                    ShoulderSideMeters, 0.05f, 2f, d.ShoulderSideMeters, warnings),
                ThirdPersonMinMeters = thirdMin,
                ThirdPersonMaxMeters = thirdMax,
                ThirdPersonStartMeters = thirdStart,
                ShoulderBackMinMeters = backMin,
                ShoulderBackMaxMeters = backMax,
                ZoomStepMeters = ConfigRule.DefaultIfOutside(nameof(ZoomStepMeters),
                    ZoomStepMeters, 0.01f, 1f, d.ZoomStepMeters, warnings),
                ShoulderHeightMeters = ConfigRule.Clamp(nameof(ShoulderHeightMeters),
                    ShoulderHeightMeters, -1f, 2f, d.ShoulderHeightMeters, warnings),
            };
        }

        // Unset (0) or out-of-range ends fall back to the default range; an inverted pair too.
        private static (float Min, float Max) ZoomRange(string minName, float min, string maxName,
            float max, float defaultMin, float defaultMax, List<string> warnings)
        {
            var safeMin = ConfigRule.DefaultIfOutside(minName, min, MinZoomMeters, MaxZoomMeters,
                defaultMin, warnings);
            var safeMax = ConfigRule.DefaultIfOutside(maxName, max, MinZoomMeters, MaxZoomMeters,
                defaultMax, warnings);
            if (safeMin <= safeMax)
                return (safeMin, safeMax);
            warnings.Add($"{minName} {safeMin} is above {maxName} {safeMax}; using the default " +
                "zoom range.");
            return (defaultMin, defaultMax);
        }
    }

    /// <summary>The mouse wheel's zoom: whole notches, clamped to a distance range.</summary>
    public static class CameraZoom
    {
        // Windows reports a notch as +-120 and other platforms as +-1; 100 splits them.
        private const float RawNotchThreshold = 100f;
        private const float RawNotchSize = 120f;

        /// <summary>Whole notches of a raw scroll value; positive is wheel up. 0 when idle.</summary>
        public static int Notches(float scrollY)
        {
            if (float.IsNaN(scrollY) || scrollY == 0f) return 0;
            var magnitude = Math.Abs(scrollY);
            var notches = Math.Max(1, (int)Math.Round(magnitude >= RawNotchThreshold ?
                magnitude / RawNotchSize : magnitude));
            return scrollY > 0f ? notches : -notches;
        }

        /// <summary>The distance after the notches; wheel up (positive) moves closer.</summary>
        public static float Apply(float meters, int notches, float stepMeters, float minMeters,
            float maxMeters) =>
            Math.Min(maxMeters, Math.Max(minMeters, meters - notches * stepMeters));
    }

    /// <summary>One gesture: a number-row key digit (1-6) and the Animator state it plays.</summary>
    [Serializable]
    public struct GestureEntry
    {
        public int Digit;
        public string StateName;
    }

    /// <summary>Key-to-gesture map and the crossfade shared by gestures and the jump.</summary>
    [Serializable]
    public struct GestureMapSettings
    {
        public GestureEntry[] Entries;
        public float BlendSeconds;
        /// <summary>The "present" gesture of the Certificate key; its clip is optional.</summary>
        public string PresentStateName;

        public static GestureMapSettings Defaults => new GestureMapSettings
        {
            Entries = new[]
            {
                new GestureEntry { Digit = 1, StateName = "Base Layer.Wave" },
                new GestureEntry { Digit = 2, StateName = "Base Layer.Bow" },
                new GestureEntry { Digit = 3, StateName = "Base Layer.Point" },
                new GestureEntry { Digit = 4, StateName = "Base Layer.Nod" },
                new GestureEntry { Digit = 5, StateName = "Base Layer.Shake" },
                new GestureEntry { Digit = 6, StateName = "Base Layer.Embarrassed" },
            },
            BlendSeconds = 0.08f,
            PresentStateName = "Base Layer.Present",
        };

        /// <summary>A clean copy: bad or duplicate entries dropped, an empty map reset to defaults.</summary>
        public GestureMapSettings Validated(List<string> warnings)
        {
            var d = Defaults;
            var kept = new List<GestureEntry>();
            foreach (var entry in Entries ?? Array.Empty<GestureEntry>())
            {
                if (entry.Digit < 1 || entry.Digit > 6)
                    warnings.Add(
                        $"Gesture key digit {entry.Digit} is outside 1..6; entry dropped.");
                else if (string.IsNullOrWhiteSpace(entry.StateName))
                    warnings.Add($"Gesture key {entry.Digit} has an empty state name; entry dropped.");
                else if (kept.Exists(k => k.Digit == entry.Digit))
                    warnings.Add($"Gesture key {entry.Digit} is mapped twice; later entry dropped.");
                else
                    kept.Add(entry);
            }

            if (kept.Count == 0)
            {
                warnings.Add("Gesture map has no valid entries; using the default map.");
                kept.AddRange(d.Entries);
            }

            return new GestureMapSettings
            {
                Entries = kept.ToArray(),
                BlendSeconds = ConfigRule.Clamp(nameof(BlendSeconds),
                    BlendSeconds, 0f, 1f, d.BlendSeconds, warnings),
                // Maps saved before the Certificate have none: use the default silently.
                PresentStateName = string.IsNullOrWhiteSpace(PresentStateName)
                    ? d.PresentStateName : PresentStateName,
            };
        }
    }

    /// <summary>Timing for the optional Standby variations.</summary>
    [Serializable]
    public struct IdleSettings
    {
        public float MinIntervalSeconds;
        public float MaxIntervalSeconds;
        public float BlendSeconds;

        public static IdleSettings Defaults => new IdleSettings
        {
            MinIntervalSeconds = 5f,
            MaxIntervalSeconds = 9f,
            BlendSeconds = 0.3f,
        };

        /// <summary>A clamped copy; each change is described in <paramref name="warnings"/>.</summary>
        public IdleSettings Validated(List<string> warnings)
        {
            var d = Defaults;
            var min = ConfigRule.Clamp(nameof(MinIntervalSeconds),
                MinIntervalSeconds, 0f, 600f, d.MinIntervalSeconds, warnings);
            var max = ConfigRule.Clamp(nameof(MaxIntervalSeconds),
                MaxIntervalSeconds, 0f, 600f, d.MaxIntervalSeconds, warnings);
            if (min > max)
            {
                warnings.Add($"MinIntervalSeconds {min} is above MaxIntervalSeconds {max}; " +
                    "using the default interval.");
                min = d.MinIntervalSeconds;
                max = d.MaxIntervalSeconds;
            }

            return new IdleSettings
            {
                MinIntervalSeconds = min,
                MaxIntervalSeconds = max,
                BlendSeconds = ConfigRule.Clamp(nameof(BlendSeconds),
                    BlendSeconds, 0f, 5f, d.BlendSeconds, warnings),
            };
        }
    }

    /// <summary>Skirt sway and flare tuning. Defaults equal the pre-config behaviour.</summary>
    [Serializable]
    public struct SkirtSettings
    {
        private const float ClearanceStartMeters = 0.12f;
        private const float FullClearanceMeters = 0.28f;
        private const float RunClearanceReleaseMetersPerSecond = 0.35f;
        private const float GroundClearanceReleaseMetersPerSecond = 0.9f;

        public float SwingDegrees;
        public float FlareDegrees;
        public float FlareSpeedDegreesPerSecond;
        public float BowUprightWeight;
        /// <summary>Maximum outward angle added to the skirt anchors at full run blend.</summary>
        public float RunFlareDegrees;
        /// <summary>Forward clearance for the skirt anchors when a running knee lifts.</summary>
        public float RunFrontClearanceMeters;
        /// <summary>Seated, the forward fold of the front skirt roots over the lap.</summary>
        public float SeatDrapeDegrees;
        /// <summary>Seated, the lift of the front skirt roots: they start under the thigh surface.</summary>
        public float SeatDrapeLiftMeters;
        /// <summary>Seated gravity on the back and side skirt panels, which rest on the seat.</summary>
        public float SeatGravityPower;
        /// <summary>Seated gravity on the front panels, which fall over the knees.</summary>
        public float SeatFrontGravityPower;

        public static SkirtSettings Defaults => new SkirtSettings
        {
            SwingDegrees = 6f,
            FlareDegrees = 8f,
            FlareSpeedDegreesPerSecond = 80f,
            BowUprightWeight = 0.8f,
            RunFlareDegrees = 22f,
            RunFrontClearanceMeters = 0.2f,
            SeatDrapeDegrees = 40f,
            SeatDrapeLiftMeters = 0.08f,
            SeatGravityPower = 1f,
            SeatFrontGravityPower = 2f,
        };

        /// <summary>Forward clearance for the current running knee lead.</summary>
        public float RunKneeClearance(float kneeLeadMeters)
        {
            var weight = (kneeLeadMeters - ClearanceStartMeters) /
                (FullClearanceMeters - ClearanceStartMeters);
            return RunFrontClearanceMeters * Math.Min(1f, Math.Max(0f, weight));
        }

        /// <summary>Clears a rising knee immediately and eases the skirt back between strides.</summary>
        public static float ReleaseRunClearance(float currentMeters, float requiredMeters,
            float runWeight, float elapsedSeconds)
        {
            var releaseMetersPerSecond = GroundClearanceReleaseMetersPerSecond +
                (RunClearanceReleaseMetersPerSecond - GroundClearanceReleaseMetersPerSecond) *
                runWeight;
            return Math.Max(requiredMeters, currentMeters - releaseMetersPerSecond * elapsedSeconds);
        }

        /// <summary>Run flare eases outward from the side and rear toward the front.</summary>
        public float RunAnchorFlare(float frontWeight) =>
            RunFlareDegrees * (0.3f + 0.7f * frontWeight);

        /// <summary>A clamped copy; each change is described in <paramref name="warnings"/>.</summary>
        public SkirtSettings Validated(List<string> warnings)
        {
            var d = Defaults;
            return new SkirtSettings
            {
                SwingDegrees = ConfigRule.Clamp(nameof(SwingDegrees),
                    SwingDegrees, 0f, 90f, d.SwingDegrees, warnings),
                FlareDegrees = ConfigRule.Clamp(nameof(FlareDegrees),
                    FlareDegrees, 0f, 60f, d.FlareDegrees, warnings),
                FlareSpeedDegreesPerSecond = ConfigRule.Clamp(
                    nameof(FlareSpeedDegreesPerSecond),
                    FlareSpeedDegreesPerSecond, 1f, 1000f, d.FlareSpeedDegreesPerSecond, warnings),
                BowUprightWeight = ConfigRule.Clamp(nameof(BowUprightWeight),
                    BowUprightWeight, 0f, 1f, d.BowUprightWeight, warnings),
                RunFlareDegrees = ConfigRule.Clamp(nameof(RunFlareDegrees),
                    RunFlareDegrees, 0f, 30f, d.RunFlareDegrees, warnings),
                RunFrontClearanceMeters = ConfigRule.Clamp(nameof(RunFrontClearanceMeters),
                    RunFrontClearanceMeters, 0f, 0.2f, d.RunFrontClearanceMeters, warnings),
                SeatDrapeDegrees = ConfigRule.Clamp(nameof(SeatDrapeDegrees),
                    SeatDrapeDegrees, 0f, 90f, d.SeatDrapeDegrees, warnings),
                SeatDrapeLiftMeters = ConfigRule.Clamp(nameof(SeatDrapeLiftMeters),
                    SeatDrapeLiftMeters, 0f, 0.2f, d.SeatDrapeLiftMeters, warnings),
                SeatGravityPower = ConfigRule.Clamp(nameof(SeatGravityPower),
                    SeatGravityPower, 0f, 5f, d.SeatGravityPower, warnings),
                SeatFrontGravityPower = ConfigRule.Clamp(nameof(SeatFrontGravityPower),
                    SeatFrontGravityPower, 0f, 5f, d.SeatFrontGravityPower, warnings),
            };
        }
    }

    /// <summary>Shape and motion of the click-to-walk Target Marker (003-16).</summary>
    [Serializable]
    public struct TargetMarkerSettings
    {
        /// <summary>Downward cone: length from its lid to its tip.</summary>
        public float ArrowLengthMeters;
        public float ArrowRadiusMeters;
        /// <summary>Tip height above the floor at the middle of the bob.</summary>
        public float ArrowTipHeightMeters;
        /// <summary>Bob amplitude, up and down from the tip height.</summary>
        public float BobMeters;
        public float BobPeriodSeconds;
        public float RingInnerRadiusMeters;
        public float RingOuterRadiusMeters;
        /// <summary>Sides of the cone and ring: 3 a triangle, 4 a square, 24 round.</summary>
        public int Segments;

        public static TargetMarkerSettings Defaults => new TargetMarkerSettings
        {
            ArrowLengthMeters = 0.3f,
            ArrowRadiusMeters = 0.12f,
            ArrowTipHeightMeters = 1f,
            BobMeters = 0.1f,
            BobPeriodSeconds = 1f,
            RingInnerRadiusMeters = 0.2f,
            RingOuterRadiusMeters = 0.25f,
            Segments = 24,
        };

        /// <summary>A clamped copy; each change is listed in <paramref name="warnings"/>.</summary>
        public TargetMarkerSettings Validated(List<string> warnings)
        {
            var d = Defaults;
            var inner = ConfigRule.Clamp(nameof(RingInnerRadiusMeters),
                RingInnerRadiusMeters, 0f, 2f, d.RingInnerRadiusMeters, warnings);
            var outer = ConfigRule.Clamp(nameof(RingOuterRadiusMeters),
                RingOuterRadiusMeters, 0.01f, 2f, d.RingOuterRadiusMeters, warnings);
            if (inner >= outer)
            {
                warnings.Add($"RingInnerRadiusMeters {inner} is not inside " +
                    $"RingOuterRadiusMeters {outer}; using the default ring.");
                inner = d.RingInnerRadiusMeters;
                outer = d.RingOuterRadiusMeters;
            }

            var segments = Math.Min(64, Math.Max(3, Segments));
            if (segments != Segments)
                warnings.Add($"Segments {Segments} is outside 3..64; using {segments}.");
            return new TargetMarkerSettings
            {
                ArrowLengthMeters = ConfigRule.Clamp(nameof(ArrowLengthMeters),
                    ArrowLengthMeters, 0.05f, 2f, d.ArrowLengthMeters, warnings),
                ArrowRadiusMeters = ConfigRule.Clamp(nameof(ArrowRadiusMeters),
                    ArrowRadiusMeters, 0.01f, 1f, d.ArrowRadiusMeters, warnings),
                ArrowTipHeightMeters = ConfigRule.Clamp(nameof(ArrowTipHeightMeters),
                    ArrowTipHeightMeters, 0f, 3f, d.ArrowTipHeightMeters, warnings),
                BobMeters = ConfigRule.Clamp(nameof(BobMeters),
                    BobMeters, 0f, 1f, d.BobMeters, warnings),
                // 0 would divide by zero in the bob; it falls back rather than clamps.
                BobPeriodSeconds = ConfigRule.DefaultIfOutside(nameof(BobPeriodSeconds),
                    BobPeriodSeconds, 0.1f, 10f, d.BobPeriodSeconds, warnings),
                RingInnerRadiusMeters = inner,
                RingOuterRadiusMeters = outer,
                Segments = segments,
            };
        }
    }
}
