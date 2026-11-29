using UnityEngine;

namespace TheCoinGameVR
{
    // Reflect a right-handed attachment into the left grip frame without
    // reflecting the mesh itself (text and asymmetric items must stay readable).
    internal static class VrHeldItemMath
    {
        internal static Vector3 FitCardScale(Vector3 meshSize, Vector3 originalScale)
        {
            Vector3 extent = Vector3.Scale(meshSize, originalScale);
            float width = Mathf.Max(Mathf.Abs(extent.x), Mathf.Max(Mathf.Abs(extent.y), Mathf.Abs(extent.z)));
            return width > 0.000001f ? originalScale * (0.0856f / width) : originalScale;
        }

        internal static Vector3 MirrorPosition(Vector3 value)
        {
            return new Vector3(-value.x, value.y, value.z);
        }

        internal static Quaternion MirrorRotation(Quaternion value)
        {
            return new Quaternion(value.x, -value.y, -value.z, value.w);
        }
    }
}
