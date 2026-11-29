using System;
using UnityEngine;

namespace TheCoinGameVR
{
    internal static class VrHandPoseMath
    {
        internal static Quaternion PalmRotation(Quaternion controllerGrip, float downDegrees, bool left)
        {
            // Local controller X BEFORE the model's left/right roll correction.
            // Positive Unity pitch lowers forward; position and input poses stay untouched.
            float pitch = (16f + downDegrees) * (float)(Math.PI / 360.0);
            float roll = (left ? -90f : 90f) * (float)(Math.PI / 360.0);
            return controllerGrip * new Quaternion((float)Math.Sin(pitch), 0f, 0f, (float)Math.Cos(pitch)) *
                new Quaternion(0f, 0f, (float)Math.Sin(roll), (float)Math.Cos(roll));
        }
    }
}
