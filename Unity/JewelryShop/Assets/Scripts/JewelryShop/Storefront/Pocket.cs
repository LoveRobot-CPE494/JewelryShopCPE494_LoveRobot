using System;
using JewelryShop.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace JewelryShop.Storefront
{
    /// <summary>A pocket on the Customer's body (Loupe Pocket now, Card Pocket later; ADR-0032).
    /// It sits at the head's position and yaw plus an offset, so it keeps its place on the body
    /// when the Customer turns, walks, teleports or bends, and does not swing on pitch or roll.
    /// A faint outline shows while a hand is near, and one buzz fires when a hand arrives.
    /// Every unwired part is skipped with one warning.</summary>
    [DefaultExecutionOrder(-50)]
    public class Pocket : MonoBehaviour
    {
        /// <summary>A hand that can reach the pocket and the haptic player that buzzes it.
        /// </summary>
        [Serializable]
        public struct Hand
        {
            [Tooltip("The hand's position, e.g. the controller or direct interactor attach.")]
            public Transform Tip;
            [Tooltip("That hand's haptic impulse player; no buzz when empty.")]
            public HapticImpulsePlayer Haptics;
        }

        [Tooltip("The Customer's head; the main camera when empty.")]
        [SerializeField] private Transform _head;
        [Tooltip("Faint outline shown while a hand is near and the item is in the pocket.")]
        [SerializeField] private GameObject _outline;
        [SerializeField] private Hand[] _hands = new Hand[0];
        [Tooltip("Metres from the head: down, side (negative = left), forward; and near distance.")]
        [SerializeField] private PocketSettings _settings = PocketSettings.Defaults;
        [SerializeField, Range(0f, 1f)] private float _buzzAmplitude = 0.3f;
        [SerializeField] private float _buzzSeconds = 0.08f;

        private bool[] _isNear = new bool[0];
        private float _yawDegrees;
        private bool _isYawSeeded;
        private bool _hasWarnedHead, _hasWarnedOutline, _hasWarnedHaptics, _hasWarnedHands;

        /// <summary>Where the pocket is now, in world space.</summary>
        public Pose Pose { get; private set; }

        private void Awake() => Pose = new Pose(transform.position, transform.rotation);

        private void Update()
        {
            var head = _head != null ? _head : (Camera.main != null ? Camera.main.transform : null);
            if (head == null)
            {
                Warn(ref _hasWarnedHead, "no head and no main camera; the pocket stays put.");
                return;
            }
            if (!_isYawSeeded)
            {
                _yawDegrees = head.eulerAngles.y;
                _isYawSeeded = true;
            }
            var forward = head.forward;
            var right = head.right;
            _yawDegrees = PocketPlacement.YawOf(forward.x, forward.z, right.x, right.z,
                _yawDegrees);
            var headPosition = head.position;
            var placed = PocketPlacement.Place(headPosition.x, headPosition.y, headPosition.z,
                _yawDegrees, _settings);
            Pose = new Pose(new Vector3(placed.X, placed.Y, placed.Z),
                Quaternion.Euler(0f, placed.YawDegrees, 0f));
            transform.SetPositionAndRotation(Pose.position, Pose.rotation);
            UpdateHands(placed);
        }

        private void UpdateHands(PocketPose pocket)
        {
            if (_hands.Length == 0)
                Warn(ref _hasWarnedHands, "no hands wired; no buzz or outline.");
            if (_isNear.Length != _hands.Length) _isNear = new bool[_hands.Length];
            bool isAnyNear = false;
            for (int i = 0; i < _hands.Length; i++)
            {
                var tip = _hands[i].Tip;
                bool isNear = false;
                if (tip == null) Warn(ref _hasWarnedHands, "a hand has no tip; it is ignored.");
                else
                {
                    var position = tip.position;
                    isNear = PocketPlacement.IsNear(
                        pocket, position.x, position.y, position.z, _settings);
                }
                if (isNear && !_isNear[i]) Buzz(_hands[i]);
                _isNear[i] = isNear;
                isAnyNear |= isNear;
            }
            if (_outline == null) Warn(ref _hasWarnedOutline, "no outline wired; none shows.");
            else if (_outline.activeSelf != isAnyNear) _outline.SetActive(isAnyNear);
        }

        private void Buzz(Hand hand)
        {
            if (hand.Haptics == null)
                Warn(ref _hasWarnedHaptics, "a hand has no haptic player; no buzz.");
            else hand.Haptics.SendHapticImpulse(_buzzAmplitude, _buzzSeconds);
        }

        private void Warn(ref bool hasWarned, string what)
        {
            if (hasWarned) return;
            hasWarned = true;
            Debug.LogWarning($"Pocket: {what}", this);
        }
    }
}
