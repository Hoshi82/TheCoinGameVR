using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using TheCoinGameVR;
using UnityEngine;

internal static class MotionFoundationTests
{
    private static int assertions;
    public static int Main(string[] args)
    {
        string managed = args[0];
        AppDomain.CurrentDomain.AssemblyResolve += (sender, eventArgs) =>
        {
            string path = System.IO.Path.Combine(managed, new AssemblyName(eventArgs.Name).Name + ".dll");
            if (!System.IO.File.Exists(path)) path = System.IO.Path.Combine(args[1], new AssemblyName(eventArgs.Name).Name + ".dll");
            return System.IO.File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
        try { Run(); TestStockIL(managed); Console.WriteLine("PASS: " + assertions + " assertions"); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new Exception(message);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run()
    {
        var gate = new MotionControlGate();
        Check(!gate.Allow(true, false), "Held trigger must not arm on startup");
        Check(!gate.Allow(true, false), "Continued hold must remain blocked");
        Check(gate.Allow(true, true), "Neutral tracked controllers must arm");
        Check(gate.Allow(true, false), "Input after neutral must work");
        Check(!gate.Allow(false, true), "Tracking loss must block even with neutral values");
        Check(!gate.Allow(true, false), "Tracking recovery with held trigger must remain blocked");
        Check(gate.Allow(true, true), "Releasing after tracking recovery must arm");
        gate.Reset();
        Check(!gate.Allow(true, false), "Mode change with held trigger must remain blocked");
        Check(gate.Allow(true, true), "Neutral after mode change must re-arm");

        var gesture = new MotionStickGesture();
        Check(!gesture.UseItem(false, true, true), "Stick down must not consume before chord detection");
        Check(gesture.UseItem(false, false, true), "Single dominant-stick release must use item");
        Check(!gesture.UseItem(false, false, true), "Use item must be a single-frame pulse");
        Check(!gesture.UseItem(false, true, true), "First half of settings chord must not consume");
        Check(!gesture.UseItem(true, true, true), "Both sticks must not consume");
        Check(!gesture.UseItem(true, false, true), "Partial chord release must not consume");
        Check(!gesture.UseItem(false, false, true), "Full chord release must not consume");
        gesture.UseItem(false, true, true);
        Check(!gesture.UseItem(false, false, false), "Tracking loss during click must not consume");
        Check(!gesture.UseItem(false, false, true), "Tracking recovery must not consume");
        gesture.UseItem(false, true, true);
        gesture.Reset();
        Check(!gesture.UseItem(false, false, true), "Mode change during click must not consume");

        var release = new MotionReleaseState();
        release.Queue(1, 100);
        release.Queue(4, 100);
        Check(release.Released(1, 100, false) && release.Released(4, 100, false), "Same-frame handoff releases must merge");
        Check(!release.Released(1, 100, true), "Classic input still held must prevent merged release");
        Check(!release.Released(2, 100, false), "Unrelated buttons must not release");
        Check(!release.Released(1, 101, false), "Release must expire after its frame");
        release.Queue(2, 101);
        Check(release.Released(2, 101, false) && !release.Released(1, 101, false), "New-frame release must not retain old masks");
        release.Queue(0, 102);
        Check(!release.Pending(102), "Empty queue must not extend a release");
        release.Reset();
        Check(!release.Pending(101), "Scene reset must clear pending release");

        var random = new System.Random(82);
        for (int i = 0; i < 200; i++)
        {
            Vector3 point = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
            var q = new Quaternion((float)random.NextDouble(), (float)random.NextDouble(),
                (float)random.NextDouble(), (float)random.NextDouble());
            float length = (float)Math.Sqrt(q.x*q.x + q.y*q.y + q.z*q.z + q.w*q.w);
            q = new Quaternion(q.x/length, q.y/length, q.z/length, q.w/length);
            Vector3 twice = VrHeldItemMath.MirrorPosition(VrHeldItemMath.MirrorPosition(point));
            Check((twice - point).sqrMagnitude < 0.000001f, "Position mirror must be reversible");
            Quaternion mirrored = VrHeldItemMath.MirrorRotation(q);
            Quaternion restored = VrHeldItemMath.MirrorRotation(mirrored);
            Check(Math.Abs(restored.x-q.x)+Math.Abs(restored.y-q.y)+Math.Abs(restored.z-q.z)+Math.Abs(restored.w-q.w) < 0.000001f,
                "Rotation mirror must be reversible");
            Vector3 expected = VrHeldItemMath.MirrorPosition(q * point);
            Vector3 actual = mirrored * VrHeldItemMath.MirrorPosition(point);
            Check((actual - expected).sqrMagnitude < 0.000001f, "Mirrored rotation must preserve the reflected grip axes");
            Vector3 fitted = VrHeldItemMath.FitCardScale(point + new Vector3(0.01f, 0.01f, 0.01f),
                new Vector3(2f, 0.3f, 5f));
            Vector3 extent = Vector3.Scale(point + new Vector3(0.01f, 0.01f, 0.01f), fitted);
            Check(Math.Abs(Math.Max(extent.x, Math.Max(extent.y, extent.z)) - 0.0856f) < 0.00001f,
                "Card width must be stable across authored mesh sizes and scales");
        }
        Vector3 emptyScale = VrHeldItemMath.FitCardScale(Vector3.zero, new Vector3(2f, 3f, 4f));
        Check(emptyScale.x == 2f && emptyScale.y == 3f && emptyScale.z == 4f, "Empty bounds must not cause invalid scale");
        foreach (bool left in new[] { true, false })
        {
            var identity = new Quaternion(0f, 0f, 0f, 1f);
            Quaternion before = VrHandPoseMath.PalmRotation(identity, 0f, left);
            Quaternion after = VrHandPoseMath.PalmRotation(identity, 30f, left);
            Vector3 forwardBefore = before * new Vector3(0f, 0f, 1f);
            Vector3 forwardAfter = after * new Vector3(0f, 0f, 1f);
            Check(forwardAfter.y < forwardBefore.y, "Both hands must tilt down with a positive correction");
            Check(Math.Abs(forwardAfter.x) < 0.00001f, "Tilt must not introduce sideways yaw");
            Quaternion yaw90 = new Quaternion(0f, (float)Math.Sqrt(0.5), 0f, (float)Math.Sqrt(0.5));
            Quaternion turned = VrHandPoseMath.PalmRotation(yaw90, 30f, left);
            Check(((turned * new Vector3(0f, 0f, 1f)) - yaw90 * forwardAfter).sqrMagnitude < 0.000001f,
                "Tilt must follow the local controller frame rather than a fixed world axis");
            Vector3 axisBefore = before * new Vector3(0f, left ? 1f : -1f, 0f);
            Vector3 axisAfter = after * new Vector3(0f, left ? 1f : -1f, 0f);
            Check((axisBefore - axisAfter).sqrMagnitude < 0.000001f, "Local pitch axis must remain fixed during correction");
        }
    }

    private static Ray ReplacementRay(Camera camera, Vector3 point) { return default(Ray); }
    private static Vector3 ReplacementPoint(ref Ray ray, float distance) { return default(Vector3); }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TestStockIL(string managed)
    {
        Type dragger = null;
        foreach (string file in new[] { "Assembly-CSharp.dll", "Assembly-CSharp-firstpass.dll" })
            dragger = dragger ?? Assembly.LoadFrom(System.IO.Path.Combine(managed, file)).GetType("UnitySampleAssets.Utility.DragRigidbody");
        Check(dragger != null, "Stock dragger must exist in installed game");
        MethodInfo update = AccessTools.Method(dragger, "Update");
        MethodInfo moveNext = dragger.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public)
            .Where(t => t.Name.StartsWith("<DragObject>")).Select(t => AccessTools.Method(t, "MoveNext")).Single();
        var ray = AccessTools.Method(typeof(MotionFoundationTests), "ReplacementRay");
        var point = AccessTools.Method(typeof(MotionFoundationTests), "ReplacementPoint");
        foreach (MethodInfo method in new[] { update, moveNext })
        {
            var input = PatchProcessor.GetOriginalInstructions(method, (ILGenerator)null);
            int labels = input.Sum(i => i.labels.Count), blocks = input.Sum(i => i.blocks.Count);
            var output = StockDragIL.Rewrite(input, method, ray, point).ToList();
            Check(output.Count(i => i.Calls(ray)) == (method == update ? 2 : 1), "Both pickup and holding must redirect their camera ray");
            Check(output.Count(i => i.Calls(point)) == (method == update ? 0 : 1), "Holding must redirect the spring target");
            Check(labels == output.Sum(i => i.labels.Count) && blocks == output.Sum(i => i.blocks.Count),
                "Rewrite must preserve branch labels and exception blocks");
        }
        bool rejected = false;
        try { StockDragIL.Rewrite(new List<CodeInstruction>(), update, ray, point).ToList(); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "Unexpected game IL must reject the patch instead of partially redirecting it");
    }
}
