namespace TheCoinGameVR
{
    internal static class VrArcadeMath
    {
        // Upstream presets are right-handed. Reflect local X, yaw and roll only.
        internal static float ForHand(float value, int actionHand)
        {
            return actionHand == 0 ? -value : value;
        }

        internal static float SeatHeight(float offset, bool seated)
        {
            return System.Math.Max(-0.45f, System.Math.Min(0.45f, offset)) + (seated ? 0.25f : 0f);
        }

        internal static float ReleasePitch(float degrees, bool skee)
        {
            return skee ? System.Math.Max(-5f, System.Math.Min(-2f, degrees))
                        : System.Math.Max(-40f, System.Math.Min(55f, degrees));
        }

        internal static int NextCabinet(int[] cabinets, int selected, int direction)
        {
            int current = System.Array.IndexOf(cabinets, selected);
            if (current < 0) return cabinets[0];
            return cabinets[(current + direction + cabinets.Length) % cabinets.Length];
        }
    }
}
