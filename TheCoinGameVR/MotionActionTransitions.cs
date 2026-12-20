namespace TheCoinGameVR
{
    // The settings shortcut must work even when gameplay motion input is disabled.
    internal sealed class MotionSettingsChord
    {
        private bool armed;
        internal void Reset() { armed = false; }

        internal bool Toggle(bool available, int leftButtons, int rightButtons)
        {
            const int stickClick = 4;
            if (!available) { Reset(); return false; }
            if (((leftButtons | rightButtons) & stickClick) == 0) armed = true;
            if (!armed || (leftButtons & rightButtons & stickClick) == 0) return false;
            armed = false;
            return true;
        }

        internal static bool AllowInput(bool selected, bool settingsOpen)
        {
            return selected || settingsOpen;
        }
    }

    internal sealed class MotionStickGesture
    {
        private bool dominantWasHeld, chord;
        internal void Reset() { dominantWasHeld = chord = false; }
        internal bool UseItem(bool support, bool dominant, bool allowed)
        {
            if (!allowed) { Reset(); return false; }
            if (support && dominant) chord = true;
            bool use = dominantWasHeld && !dominant && !chord;
            dominantWasHeld = dominant;
            if (!support && !dominant) chord = false;
            return use;
        }
    }

    internal sealed class MotionReleaseState
    {
        private int frame = -1, buttons;
        internal void Reset() { frame = -1; buttons = 0; }
        internal void Queue(int held, int currentFrame)
        {
            if (held == 0) return;
            if (frame != currentFrame) buttons = 0;
            buttons |= held;
            frame = currentFrame;
        }
        internal bool Pending(int currentFrame) { return frame == currentFrame; }
        internal bool Released(int mask, int currentFrame, bool classicHeld)
        {
            return Pending(currentFrame) && (buttons & mask) != 0 && !classicHeld;
        }
    }
}
