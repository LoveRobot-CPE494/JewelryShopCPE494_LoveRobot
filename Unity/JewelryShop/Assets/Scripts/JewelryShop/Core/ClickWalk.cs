using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>Steers Cheryll along NavMesh path corners on the floor (x, z in meters).</summary>
    public sealed class ClickWalk
    {
        private readonly float _arrivalMeters;
        private (float X, float Z)[] _corners = Array.Empty<(float X, float Z)>();
        private int _next;

        public ClickWalk(float arrivalMeters)
        {
            _arrivalMeters = arrivalMeters;
        }

        /// <summary>Whether a walk is under way.</summary>
        public bool IsWalking => _next < _corners.Length;

        /// <summary>The walk's end point; none once arrived, cancelled or empty.</summary>
        public bool TryGetDestination(out (float X, float Z) destination)
        {
            destination = IsWalking ? _corners[_corners.Length - 1] : default;
            return IsWalking;
        }

        /// <summary>The panel status line for the movement mode.</summary>
        public static string StatusText(bool isClickToWalk)
        {
            return isClickToWalk ? "Movement: Click-to-walk" : "Movement: WASD";
        }

        /// <summary>Begins a walk along the corners; an empty path walks nowhere.</summary>
        public void Start(IReadOnlyList<(float X, float Z)> corners)
        {
            _corners = new (float X, float Z)[corners.Count];
            for (var i = 0; i < corners.Count; i++)
                _corners[i] = corners[i];
            _next = 0;
        }

        /// <summary>Stops the walk.</summary>
        public void Cancel()
        {
            _next = _corners.Length;
        }

        /// <summary>The unit direction to walk from here; zero once arrived or cancelled.</summary>
        public (float X, float Z) Steer(float x, float z)
        {
            while (IsWalking)
            {
                var dx = _corners[_next].X - x;
                var dz = _corners[_next].Z - z;
                var distance = (float)Math.Sqrt(dx * dx + dz * dz);
                if (distance > _arrivalMeters)
                    return (dx / distance, dz / distance);
                _next++;
            }

            return (0f, 0f);
        }
    }
}
