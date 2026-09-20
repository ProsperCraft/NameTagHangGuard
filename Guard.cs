using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace NameTagHangGuard;

public static class Guard
{
    public const double MaxDistance = 128;
    public const string HarmonyId = "com.prospercraft.nametaghangguard";
    [ThreadStatic] private static int nameTagDepth;
    private static long blocked;
    private static long nextLog;
    public static ILogger? Logger { get; set; }
    public static long Blocked => Interlocked.Read(ref blocked);

    // Check actual endpoints too: a small base-position separation alone cannot
    // bound rays produced by malformed eye offsets or collision-box heights.
    public static bool SafeSegment(Vec3d? from, Vec3d? to)
    {
        if (from == null || to == null) return false;
        if (!double.IsFinite(from.X) || !double.IsFinite(from.Y) || !double.IsFinite(from.Z)
            || !double.IsFinite(to.X) || !double.IsFinite(to.Y) || !double.IsFinite(to.Z)) return false;
        // Vanilla converts chunk coordinates to int. Reject unrepresentable
        // world coordinates as well as enormous/overflowed separations.
        const double limit = int.MaxValue - 1024d;
        if (Math.Abs(from.X) > limit || Math.Abs(from.Y) > limit || Math.Abs(from.Z) > limit
            || Math.Abs(to.X) > limit || Math.Abs(to.Y) > limit || Math.Abs(to.Z) > limit) return false;
        double dx = to.X - from.X, dy = to.Y - from.Y, dz = to.Z - from.Z;
        return dx * dx + dy * dy + dz * dz <= MaxDistance * MaxDistance;
    }

    // Positional argument names avoid depending on upstream parameter names.
    public static bool NameTagPrefix(Entity? __1, Entity? __2, ref bool __result, out bool __state)
    {
        __state = false;
        if (__1?.Pos == null || __2?.Pos == null
            || __1.Pos.Dimension != __2.Pos.Dimension
            || !SafeSegment(__1.Pos.XYZ, __2.Pos.XYZ))
        {
            __result = false;
            Report("target distance, dimension, or coordinates", __2?.EntityId);
            return false;
        }
        nameTagDepth++;
        __state = true;
        return true;
    }

    public static Exception? NameTagFinalizer(bool __state, Exception? __exception)
    {
        if (__state) nameTagDepth--;
        // Never swallow exceptions; only restore the thread-local scope.
        return __exception;
    }

    public static bool RayPrefix(Vec3d? __1, Vec3d? __2, ref bool __result)
    {
        if (nameTagDepth == 0 || SafeSegment(__1, __2)) return true;
        __result = false;
        Report("name-tag ray endpoints", null);
        return false;
    }

    private static void Report(string reason, long? entityId)
    {
        long total = Interlocked.Increment(ref blocked);
        long now = Environment.TickCount64;
        long previous = Interlocked.Read(ref nextLog);
        if (now < previous || Interlocked.CompareExchange(ref nextLog, now + 30000, previous) != previous) return;
        Logger?.Warning("[Name Tag Hang Guard] Blocked unsafe {0}; target={1}, thread={2}, total={3}, cap={4} blocks. Further messages limited to once per 30 seconds.",
            reason, entityId?.ToString() ?? "unknown", Environment.CurrentManagedThreadId, total, MaxDistance);
    }

    public static (MethodInfo? NameTag, MethodInfo? Ray) Resolve(Assembly assembly)
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
        var nameTag = assembly.GetType("thebasics.ModSystems.ChatUiSystem.NameTagRenderRangePatches")?
            .GetMethod("CanSeeCached", flags, null, [typeof(IWorldAccessor), typeof(Entity), typeof(Entity)], null);
        var ray = assembly.GetType("thebasics.Utilities.VisibilityUtils")?
            .GetMethod("IsRayClear", flags, null, [typeof(IWorldAccessor), typeof(Vec3d), typeof(Vec3d), typeof(bool), typeof(BlockFilter)], null);
        return (nameTag?.ReturnType == typeof(bool) ? nameTag : null,
                ray?.ReturnType == typeof(bool) ? ray : null);
    }

    public static void Install(Harmony harmony, MethodInfo nameTag, MethodInfo ray)
    {
        try
        {
            harmony.Patch(ray, prefix: new HarmonyMethod(typeof(Guard), nameof(RayPrefix)) { priority = Priority.First });
            harmony.Patch(nameTag,
                prefix: new HarmonyMethod(typeof(Guard), nameof(NameTagPrefix)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(Guard), nameof(NameTagFinalizer)));
        }
        catch
        {
            harmony.UnpatchAll(harmony.Id);
            throw;
        }
    }
}
