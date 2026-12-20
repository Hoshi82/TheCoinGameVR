using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace TheCoinGameVR
{
    public partial class TheCoinGameVRMod
    {
        private bool stockHandDragLogged;

        private void InstallStockHandDrag()
        {
            if (motionOwner != this) return;
            MethodInfo update = null, moveNext = null;
            try
            {
                Type dragger = AccessTools.TypeByName("UnitySampleAssets.Utility.DragRigidbody");
                update = AccessTools.Method(dragger, "Update");
                if (dragger != null)
                    foreach (Type nested in dragger.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                        if (nested.Name.StartsWith("<DragObject>", StringComparison.Ordinal))
                            moveNext = AccessTools.Method(nested, "MoveNext");
                if (update == null || moveNext == null)
                    throw new MissingMethodException("Stock DragRigidbody Update / DragObject.MoveNext");
                var patch = new HarmonyMethod(typeof(TheCoinGameVRMod), nameof(PatchStockDragRay));
                motionPatches.Patch(update, transpiler: patch);
                motionPatches.Patch(moveNext, transpiler: patch);
                MelonLogger.Msg("MOTION TEST B: Stock physics pickup and holding use the dominant hand in Motion mode.");
            }
            catch (Exception ex)
            {
                // Never leave pickup redirected while holding still uses the head.
                if (update != null) motionPatches.Unpatch(update, HarmonyPatchType.Transpiler, motionPatches.Id);
                if (moveNext != null) motionPatches.Unpatch(moveNext, HarmonyPatchType.Transpiler, motionPatches.Id);
                MelonLogger.Warning("Stock motion drag hooks unavailable: " + ex);
            }
        }

        private static IEnumerable<CodeInstruction> PatchStockDragRay(IEnumerable<CodeInstruction> instructions,
            MethodBase __originalMethod)
        {
            var replacementRay = AccessTools.Method(typeof(TheCoinGameVRMod), nameof(StockDragHandRay));
            var replacementPoint = AccessTools.Method(typeof(TheCoinGameVRMod), nameof(StockDragHandPoint));
            return StockDragIL.Rewrite(instructions, __originalMethod, replacementRay, replacementPoint);
        }

        private static Ray StockDragHandRay(Camera camera, Vector3 screenPoint)
        {
            var owner = motionOwner;
            if (owner != null && owner.TryGetActionHandAim(out Ray ray))
            {
                if (!owner.stockHandDragLogged)
                {
                    owner.stockHandDragLogged = true;
                    MelonLogger.Msg("MOTION_STOCK_DRAG: camera ray replaced by dominant-controller ray.");
                }
                return ray;
            }
            return camera.ScreenPointToRay(screenPoint);
        }

        // The original Ray instance call takes the address of this value type.
        private static Vector3 StockDragHandPoint(ref Ray ray, float stockDistance)
        {
            var owner = motionOwner;
            return owner != null && owner.TryGetActionHandAim(out Ray current)
                ? current.GetPoint(0.12f) : ray.GetPoint(stockDistance);
        }
    }
}
