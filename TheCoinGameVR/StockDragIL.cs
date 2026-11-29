using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace TheCoinGameVR
{
    internal static class StockDragIL
    {
        internal static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions,
            MethodBase original, MethodInfo replacementRay, MethodInfo replacementPoint)
        {
            var screenRay = AccessTools.Method(typeof(Camera), "ScreenPointToRay", new[] { typeof(Vector3) });
            var point = AccessTools.Method(typeof(Ray), "GetPoint", new[] { typeof(float) });
            int rays = 0, points = 0;
            var result = new List<CodeInstruction>();
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(screenRay))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacementRay;
                    rays++;
                }
                else if (instruction.Calls(point))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacementPoint;
                    points++;
                }
                result.Add(instruction);
            }
            bool coroutine = original.Name == "MoveNext";
            if (rays != (coroutine ? 1 : 2) || points != (coroutine ? 1 : 0))
                throw new InvalidOperationException("Unexpected stock drag IL layout: rays=" + rays + ", points=" + points);
            return result;
        }
    }
}
