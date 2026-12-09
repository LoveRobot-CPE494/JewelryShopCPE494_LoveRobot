namespace JewelryShop.Core
{
    /// <summary>
    /// When the Customer's sneakers hit the floor (#502): one step per stride of grounded
    /// walking caused by the stick. Distance-based, so a slower walk is a slower cadence and a
    /// stick held into a wall (no displacement) is silent. Plain C#; the Storefront adapter
    /// measures the displacement.
    /// </summary>
    public sealed class FootstepCadence
    {
        private readonly float _stride;
        private readonly float _maxSpeed;
        private float _progress;

        /// <param name="strideMeters">Walked distance between two steps.</param>
        /// <param name="maxWalkSpeed">Faster than this in one frame is a teleport or recenter,
        /// not walking: it is dropped and progress resets.</param>
        public FootstepCadence(float strideMeters, float maxWalkSpeed = 6f)
        {
            _stride = strideMeters > 0.01f ? strideMeters : 0.01f;
            _maxSpeed = maxWalkSpeed;
            Reset();
        }

        /// <summary>Forget progress; the next step needs half a stride (a foot lifts at once).</summary>
        public void Reset() => _progress = _stride * 0.5f;

        /// <summary>One frame. <paramref name="distance"/> is the horizontal metres the stick
        /// moved her this frame. Returns true when a step lands.</summary>
        public bool Advance(float dt, bool stickActive, bool grounded, float distance)
        {
            if (!stickActive || !grounded || dt <= 0f)
            {
                Reset();
                return false;
            }
            if (distance / dt > _maxSpeed)
            {
                Reset();
                return false;
            }
            _progress += distance;
            if (_progress < _stride) return false;
            _progress -= _stride;
            return true;
        }
    }
}
