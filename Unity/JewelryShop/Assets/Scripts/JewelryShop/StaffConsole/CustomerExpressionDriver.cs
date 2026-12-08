using JewelryShop.Core;
using UnityEngine;
using UniVRM10;

namespace JewelryShop.StaffConsole
{
    /// <summary>
    /// Blinks the Customer Avatar (Alice) at a random 2-6 s interval, neutral face (ADR-0019).
    /// Writes only the blink channel: no emotion presets, no gestures, never aa (VoiceChat).
    /// </summary>
    public sealed class CustomerExpressionDriver : MonoBehaviour
    {
        [SerializeField] private Vrm10Instance _avatar;

        private ExpressionBlender _blender;

        private void Reset()
        {
            _avatar = GetComponent<Vrm10Instance>();
        }

        private void Awake()
        {
            if (_avatar == null)
                _avatar = GetComponentInChildren<Vrm10Instance>();
            if (_avatar == null)
            {
                Debug.LogWarning("CustomerExpressionDriver has no Vrm10Instance; doing nothing.",
                    this);
                enabled = false;
                return;
            }

            var s = ExpressionSettings.Defaults;
            s.DefaultSmileWeight = 0f;
            _blender = new ExpressionBlender(s);
        }

        private void Update()
        {
            var w = _blender.Tick(Time.deltaTime, false);
            _avatar.Runtime.Expression.SetWeight(ExpressionKey.Blink, w.Blink);
        }
    }
}
