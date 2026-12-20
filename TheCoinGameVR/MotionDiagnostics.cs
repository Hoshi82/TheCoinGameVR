using System;
using System.Runtime.InteropServices;
using MelonLoader;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        [DllImport(NativeDll, CallingConvention = CallingConvention.Cdecl)]
        private static extern int TCGVR_GetMotionInitResult();

        private void LogMotionControllerStatus()
        {
            try
            {
                MelonLogger.Msg("MOTION_STATUS: test=arcade-C mode=" + inputMode.Value +
                    " active=" + (MotionInputSelected ? "Motion" : "Classic") +
                    " actionHand=" + (DominantHandIndex == 0 ? "Left" : "Right") +
                    " nativeInit=" + TCGVR_GetMotionInitResult() + " sampleBytes=" + Marshal.SizeOf(typeof(MotionSample)) +
                    " handAim=" + handAimEnabled + " stickPitch=" + seatedAimEnabled +
                    " handTiltDownDegrees=" + handTiltDown.Value + " bindings=" + controllerBindings.Value);
                for (int hand = 0; hand < 2; hand++)
                {
                    int available = TCGVR_GetMotionSample(hand, out MotionSample s);
                    MelonLogger.Msg("MOTION_CONTROLLER: hand=" + (hand == 0 ? "Left" : "Right") +
                        " available=" + available + " gripValid=" + s.gripValid + " aimValid=" + s.aimValid +
                        " trigger=" + s.trigger.ToString("F2") + " squeeze=" + s.squeeze.ToString("F2") +
                        " buttons=" + s.buttons + " stick=" + s.sx.ToString("F2") + "," + s.sy.ToString("F2"));
                }
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException)
            { MelonLogger.Warning("MOTION_STATUS unavailable: " + ex.Message); }
        }
    }
}
