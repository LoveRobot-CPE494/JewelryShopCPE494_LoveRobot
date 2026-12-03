using System;
using System.Collections.Generic;

namespace JewelryShop.Core
{
    /// <summary>The two headset modes (ADR-0026): Game is the Storefront, AR is the Teleop scene.</summary>
    public enum AppMode { Game, Ar }

    /// <summary>What the mode switch needs from the scene it runs in.</summary>
    public interface IModeSwitchHost
    {
        /// <summary>Start shutting the Staff Link down; a no-op where the scene has none.</summary>
        void BeginLinkShutdown();

        /// <summary>True once the Staff Link is fully stopped (true where the scene has none).</summary>
        bool IsLinkShutDown { get; }

        /// <summary>Load the scene of <paramref name="mode"/>, replacing the current one.</summary>
        void LoadScene(AppMode mode);
    }

    /// <summary>
    /// Switches between AR and Game Mode. Entering AR shuts the Staff Link down first and waits for
    /// it to stop, so the Teleop scene never starts beside a live connection; returning to Game
    /// just loads the Storefront, which then starts its link afresh. Selecting the current mode, or
    /// asking again while a switch runs, does nothing.
    /// </summary>
    public sealed class ModeSwitcher
    {
        private readonly IModeSwitchHost _host;
        private readonly float _maxShutdownSeconds;
        private bool _isLoaded;
        private float _waitedSeconds;

        public ModeSwitcher(AppMode current, IModeSwitchHost host, float maxShutdownSeconds = 3f)
        {
            Current = current;
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _maxShutdownSeconds = maxShutdownSeconds;
        }

        public AppMode Current { get; }

        /// <summary>A switch has begun; the scene load follows.</summary>
        public bool IsSwitching { get; private set; }

        /// <summary>
        /// Raised when the wait for the Staff Link to stop ran out and the scene loads anyway.
        /// </summary>
        public event Action ShutdownTimedOut;

        /// <summary>Raised when the scene could not be loaded; the switcher is usable again.</summary>
        public event Action<Exception> LoadFailed;

        public void Request(AppMode target)
        {
            if (target == Current || IsSwitching) return;
            IsSwitching = true;
            _waitedSeconds = 0f;
            if (target == AppMode.Ar) _host.BeginLinkShutdown();
            else Load(target);
        }

        /// <summary>Call every frame.</summary>
        public void Tick(float deltaSeconds)
        {
            if (!IsSwitching || _isLoaded) return;
            _waitedSeconds += deltaSeconds;
            if (!_host.IsLinkShutDown && _waitedSeconds < _maxShutdownSeconds) return;
            if (!_host.IsLinkShutDown) ShutdownTimedOut?.Invoke();
            Load(AppMode.Ar);
        }

        private void Load(AppMode mode)
        {
            _isLoaded = true;   // the scene is on its way; nothing may load a second time
            try
            {
                _host.LoadScene(mode);
            }
            catch (Exception e)
            {
                // The scene never came (not in Build Settings, say): let the menu try again.
                _isLoaded = false;
                IsSwitching = false;
                LoadFailed?.Invoke(e);
            }
        }
    }

    /// <summary>The slots of the right Hand Menu (ADR-0026): AR, Game and Home, both modes.</summary>
    public static class RightHandMenu
    {
        public const string HomeReason = "AR Mode only";

        /// <summary>
        /// AR at the left, Game at the top, Home at the right (Back is at the bottom). The current
        /// mode's slot is marked and does nothing; Home runs <paramref name="home"/> in AR Mode
        /// and is disabled in Game Mode, where no arm is driven.
        /// </summary>
        public static IReadOnlyList<HandMenuSlot> Build(
            AppMode current, Action<AppMode> switchTo, Action home) =>
            new List<HandMenuSlot>
            {
                new HandMenuSlot("AR", () => switchTo(AppMode.Ar), isCurrent: current == AppMode.Ar),
                new HandMenuSlot("Game", () => switchTo(AppMode.Game), isCurrent: current == AppMode.Game),
                current == AppMode.Ar
                    ? new HandMenuSlot("Home", home)
                    : new HandMenuSlot("Home", () => { }, isEnabled: false, reason: HomeReason),
            };
    }
}
