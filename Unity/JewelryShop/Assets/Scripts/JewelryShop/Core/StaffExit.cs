namespace JewelryShop.Core
{
    /// <summary>The words of the exit confirmation for one Staff Call state.</summary>
    public readonly struct StaffExitText
    {
        /// <summary>Pairs the three lines.</summary>
        public StaffExitText(string title, string body, string confirmLabel)
        {
            Title = title;
            Body = body;
            ConfirmLabel = confirmLabel;
        }

        /// <summary>The question.</summary>
        public string Title { get; }

        /// <summary>What exiting does now.</summary>
        public string Body { get; }

        /// <summary>The confirm button.</summary>
        public string ConfirmLabel { get; }
    }

    /// <summary>The exit confirmation of the Staff Console (spec 041).</summary>
    public static class StaffExitDialogText
    {
        /// <summary>The copy for a Staff Call state: idle, ringing or Serving.</summary>
        public static StaffExitText For(StaffCallState state) => state switch
        {
            StaffCallState.Incoming => new StaffExitText("Exit the Staff Console?",
                "A customer is waiting for an answer. Exiting leaves the Staff Call unanswered.",
                "Exit"),
            StaffCallState.Serving => new StaffExitText("Exit the Staff Console?",
                "You are serving a customer. Exiting will end the call.", "End Call and Exit"),
            _ => new StaffExitText("Exit the Staff Console?",
                "The Staff Link will be closed and the Console will shut down.", "Exit"),
        };

        /// <summary>True when confirming must hang up first.</summary>
        public static bool EndsCall(StaffCallState state) => state == StaffCallState.Serving;
    }

    /// <summary>What the caller must do on this frame of the exit.</summary>
    public enum StaffExitStep { Wait, HangUp, ShutDownLink, Quit }

    /// <summary>
    /// The order of a confirmed exit: hang up an active call, give the message a moment to
    /// leave, shut the Staff Link down, then quit once it is down (or after a timeout).
    /// </summary>
    public sealed class StaffExitSequence
    {
        /// <summary>Seconds the HangUp message gets to leave before the link goes down.</summary>
        public const float HangUpGraceSeconds = 0.3f;

        /// <summary>Seconds to wait for the link to stop before quitting anyway.</summary>
        public const float ShutDownTimeoutSeconds = 3f;

        private enum Phase { NotStarted, HangUp, Grace, ShutDown, Waiting, Done }

        private Phase _phase = Phase.NotStarted;
        private float _seconds;

        /// <summary>True from Begin until Quit was returned.</summary>
        public bool IsRunning => _phase != Phase.NotStarted && _phase != Phase.Done;

        /// <summary>Starts the exit; ignored while one runs.</summary>
        public void Begin(bool isCallActive)
        {
            if (_phase != Phase.NotStarted) return;
            _phase = isCallActive ? Phase.HangUp : Phase.ShutDown;
            _seconds = 0f;
        }

        /// <summary>Advances by one frame and says what to do now.</summary>
        public StaffExitStep Tick(float deltaSeconds, bool isLinkShutDown)
        {
            switch (_phase)
            {
                case Phase.HangUp:
                    _phase = Phase.Grace;
                    _seconds = 0f;
                    return StaffExitStep.HangUp;
                case Phase.Grace:
                    _seconds += deltaSeconds;
                    if (_seconds < HangUpGraceSeconds) return StaffExitStep.Wait;
                    _phase = Phase.ShutDown;
                    return Tick(0f, isLinkShutDown);
                case Phase.ShutDown:
                    _phase = Phase.Waiting;
                    _seconds = 0f;
                    return StaffExitStep.ShutDownLink;
                case Phase.Waiting:
                    _seconds += deltaSeconds;
                    if (!isLinkShutDown && _seconds < ShutDownTimeoutSeconds)
                        return StaffExitStep.Wait;
                    _phase = Phase.Done;
                    return StaffExitStep.Quit;
                default:
                    return StaffExitStep.Wait;
            }
        }
    }
}
