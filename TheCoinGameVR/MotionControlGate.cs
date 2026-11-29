namespace TheCoinGameVR
{
    // A tracking interruption or input-mode change must never reactivate a
    // trigger/grip still being held. Both physical controllers must be neutral.
    internal sealed class MotionControlGate
    {
        private bool armed;
        internal void Reset() { armed = false; }
        internal bool Allow(bool bothTracked, bool bothNeutral)
        {
            if (!bothTracked) { armed = false; return false; }
            if (!armed) armed = bothNeutral;
            return armed;
        }
    }
}
