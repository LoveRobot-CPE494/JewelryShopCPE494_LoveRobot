using JewelryShop.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace JewelryShop.Storefront
{
    /// <summary>The wow effect when the Gem Details Panel opens (#99, brief 4a.iv, ADR-0013): the
    /// panel grows with an ease-out-back, a sparkle bursts around the held Gem tinted with its
    /// Color, a light sweeps across it, a chime plays and the Controller pulses. Fires only on the
    /// flow's Opened event; every unassigned part is skipped with one warning. Scales the panel
    /// only; GemDetailsBehaviour owns its position.</summary>
    public class GemDetailsEffect : MonoBehaviour
    {
        [SerializeField] private GemDetailsBehaviour _details;
        [Tooltip("The Gem Details Panel root (the same object GemDetailsBehaviour toggles).")]
        [SerializeField] private Transform _panel;
        [SerializeField] private float _growSeconds = 0.3f;
        [Tooltip("Sparkle burst; placed at the held Gem and tinted with its Color.")]
        [SerializeField] private ParticleSystem _sparkle;
        [Tooltip("Small light or glint object, shown only during the sweep.")]
        [SerializeField] private Transform _lightSweep;
        [SerializeField] private float _sweepSeconds = 0.4f;
        [Tooltip("Metres either side of the Gem the light travels.")]
        [SerializeField] private float _sweepHalfWidthM = 0.06f;
        [SerializeField] private AudioSource _audio;
        [Tooltip("Empty = a generated chime.")]
        [SerializeField] private AudioClip _chime;
        [SerializeField] private HapticImpulsePlayer _haptics;
        [SerializeField, Range(0f, 1f)] private float _hapticAmplitude = 0.5f;
        [SerializeField] private float _hapticSeconds = 0.1f;

        private Vector3 _panelScale;
        private float _elapsed = float.MaxValue; // idle until Opened
        private float _sweepElapsed = float.MaxValue;
        private Vector3 _sweepCentre;
        private Vector3 _sweepAxis;
        private bool _warned;
        private AudioClip _generatedChime;

        private bool IsWired => _details != null && _panel != null;

        private void OnEnable()
        {
            if (!IsWired)
            {
                Debug.LogWarning("GemDetailsEffect: details behaviour or panel is unwired; no opening effect.", this);
                return;
            }
            _panelScale = _panel.localScale;
            if (_lightSweep != null) _lightSweep.gameObject.SetActive(false);
            _details.Flow.Opened += OnOpened;
        }

        private void OnDisable()
        {
            if (!IsWired) return;
            _details.Flow.Opened -= OnOpened;
            _elapsed = _sweepElapsed = float.MaxValue;
            _panel.localScale = _panelScale; // never leave the panel half-grown
            if (_lightSweep != null) _lightSweep.gameObject.SetActive(false);
        }

        private void OnOpened(GemDetails shown)
        {
            _elapsed = 0f;
            _panel.localScale = Vector3.zero;

            var gem = _details.HeldGem;
            var at = gem != null ? gem.position : _panel.position;
            Sparkle(at, shown.Key.Color);
            StartSweep(at);

            if (_audio == null) Warn("audio source");
            else
            {
                _audio.Stop(); // a quick reopen restarts the chime, never overlaps it
                if (_chime == null && _generatedChime == null) _generatedChime = MakeChime(); // not ??=: Unity fake-null
                _audio.clip = _chime != null ? _chime : _generatedChime;
                _audio.Play();
            }
            if (_haptics == null) Warn("haptic player");
            else _haptics.SendHapticImpulse(_hapticAmplitude, _hapticSeconds);
        }

        private void Sparkle(Vector3 at, GemColor color)
        {
            if (_sparkle == null) { Warn("sparkle particle system"); return; }
            _sparkle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _sparkle.transform.position = at;
            var main = _sparkle.main;
            main.startColor = OrderTray.ColorOf(color);
            _sparkle.Play();
        }

        private void StartSweep(Vector3 at)
        {
            if (_lightSweep == null) { Warn("light sweep"); return; }
            var cam = Camera.main;
            _sweepAxis = cam != null ? cam.transform.right : Vector3.right;
            _sweepCentre = at;
            _sweepElapsed = 0f;
            Sweep(0f);
        }

        private void Sweep(float p)
        {
            _lightSweep.gameObject.SetActive(p < 1f);
            _lightSweep.position = _sweepCentre + _sweepAxis * Mathf.Lerp(-_sweepHalfWidthM, _sweepHalfWidthM, p);
        }

        private void Update()
        {
            if (_elapsed < _growSeconds)
            {
                _elapsed += Time.deltaTime;
                _panel.localScale = _panelScale * ApprovedAnimation.Scale(ApprovedAnimation.Progress(_elapsed, _growSeconds));
            }
            if (_lightSweep != null && _sweepElapsed < _sweepSeconds)
            {
                _sweepElapsed += Time.deltaTime;
                Sweep(ApprovedAnimation.Progress(_sweepElapsed, _sweepSeconds));
            }
        }

        private void Warn(string what)
        {
            if (_warned) return;
            _warned = true;
            Debug.LogWarning($"GemDetailsEffect: {what} is unwired; that part of the opening effect is skipped.", this);
        }

        private static AudioClip MakeChime()
        {
            const int rate = 44100, length = rate / 3;
            var data = new float[length];
            for (var i = 0; i < length; i++)
            {
                var t = (float)i / rate;
                var tone = Mathf.Sin(2f * Mathf.PI * 1318f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1976f * t);
                data[i] = tone * 0.2f * (1f - (float)i / length);
            }
            var clip = AudioClip.Create("GeneratedChime", length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
