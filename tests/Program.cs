using System.Reflection;
using System.Runtime.Loader;
using HarmonyLib;
using NameTagHangGuard;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

string game = Environment.GetEnvironmentVariable("VINTAGE_STORY") ?? throw new Exception("Set VINTAGE_STORY");
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    foreach (string dir in new[] {game, Path.Combine(game, "Lib"), Path.Combine(game, "Mods")})
    {
        string path = Path.Combine(dir, name.Name + ".dll");
        if (File.Exists(path)) return context.LoadFromAssemblyPath(path);
    }
    return null;
};
Run(args[0]);

static void Run(string basicsPath)
{
    int assertions = 0;
    void Check(bool ok, string label) { if (!ok) throw new Exception(label); assertions++; }
    var start = new Vec3d(127333.85176879854, 244.76715004444122, 143593.82302610489);
    var end = new Vec3d(58057.10460852879, 140.71444556117057, 65474.39689731046);
    Check(!Guard.SafeSegment(start, end), "captured 104412-block ray");
    Check(Guard.SafeSegment(new(), new(128, 0, 0)), "inclusive cap");
    Check(!Guard.SafeSegment(new(), new(128.01, 0, 0)), "over cap");
    Check(!Guard.SafeSegment(new(), new(100, 100, 0)), "3D distance");
    foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.MaxValue })
        Check(!Guard.SafeSegment(new(invalid, 0, 0), new(invalid, 0, 0)), "invalid coordinates");
    Check(!Guard.SafeSegment(null, new()), "null vector");

    var basics = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(basicsPath));
    var methods = Guard.Resolve(basics);
    Check(methods.NameTag != null && methods.Ray != null, "actual The Basics signatures");
    var world = DispatchProxy.Create<IWorldAccessor, TestWorld>();
    var state = (TestWorld)(object)world;
    var log = DispatchProxy.Create<ILogger, TestLogger>();
    Guard.Logger = log;
    var observer = new TestEntity { EntityId = 1, LocalEyePos = new(0, 1.6, 0) };
    observer.Pos.SetPos(start);
    var target = new TestEntity { EntityId = 2, LocalEyePos = new(0, 1.6, 0) };
    target.Pos.SetPos(end);
    bool See() => (bool)methods.NameTag!.Invoke(null, [world, observer, target])!;
    bool Ray(Vec3d a, Vec3d b) => (bool)methods.Ray!.Invoke(null, [world, a, b, false, null])!;
    var harmony = new Harmony(Guard.HarmonyId + ".tests");
    Guard.Install(harmony, methods.NameTag!, methods.Ray!);
    try
    {
        Check(!See() && state.Rays == 0 && state.ClockReads == 0, "far target skipped BEFORE original/cache");
        Check(!See() && ((TestLogger)(object)log).Warnings == 1, "rate-limited diagnostics");
        target.Pos.SetPos(start.AddCopy(10, 0, 0));
        Check(See() && state.Rays == 1, "nearby real LOS unchanged");
        int previous = state.Rays;
        target.Pos.Dimension = observer.Pos.Dimension + 1;
        Check(!See() && state.Rays == previous, "cross dimension rejected even with cached visibility");
        target.Pos.Dimension = observer.Pos.Dimension;
        target.EntityId++;
        target.LocalEyePos = new(104412, 0, 0);
        target.CollisionBox = new Cuboidf(0, 0, 0, 1, 1044120, 1);
        Check(!See() && state.Rays == previous, "eye and both body samples bounded");
        // Outside name-tag scope, hearing and all other callers remain unchanged.
        Check(Ray(start, end) && state.Rays == previous + 1, "unrelated LOS not capped; scope restored");
        target.EntityId++;
        target.LocalEyePos = new(0, 1.6, 0);
        target.CollisionBox = null;
        state.ThrowClock = true;
        try { See(); throw new Exception("expected upstream exception"); }
        catch (TargetInvocationException ex) { Check(ex.InnerException is InvalidOperationException, "exception not swallowed"); }
        state.ThrowClock = false;
        previous = state.Rays;
        Check(Ray(start, end) && state.Rays == previous + 1, "scope restored on exception");
        // Reinstall exercises disposal/reconnect without duplicate patches.
        harmony.UnpatchAll(harmony.Id);
        Guard.Install(harmony, methods.NameTag!, methods.Ray!);
        target.Pos.SetPos(end);
        previous = state.Rays;
        Check(!See() && state.Rays == previous, "reinstall still guards");
    }
    finally { harmony.UnpatchAll(harmony.Id); Guard.Logger = null; }
    Console.WriteLine($"PASS: {assertions} assertions, including real The Basics Harmony interception.");
}

public class TestEntity : Entity { }

public class TestWorld : DispatchProxy
{
    public int Rays, ClockReads;
    public bool ThrowClock;
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name == "get_ElapsedMilliseconds")
        {
            ClockReads++;
            if (ThrowClock) throw new InvalidOperationException("test original exception");
            return 1000L;
        }
        if (method.Name == "RayTraceForSelection") { Rays++; return null; }
        throw new Exception("Unexpected world call: " + method.Name);
    }
}
public class TestLogger : DispatchProxy
{
    public int Warnings;
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name == "Warning") Warnings++;
        return null;
    }
}
