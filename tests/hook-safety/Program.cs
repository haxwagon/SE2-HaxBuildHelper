using HarmonyLib;
using SE2Core;
using System.Runtime.CompilerServices;

// Runs in a fresh console process. The only patched method is this test's Tick.
static void Require(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

var root = Directory.CreateTempSubdirectory("hax-hook-");
try
{
    Log.Init("TestPlugin");
    Log.Write("startup");
    Log.Flush();
    Require(Log.Path == null, "Bootstrap opened a file");
    var profile = root.CreateSubdirectory(Log.Short);
    for (int i = 0; i < 9; i++)
        File.WriteAllText(Path.Combine(profile.FullName, $"TestPlugin_20260101_00000{i}_20.log"), "");
    string unrelated = Path.Combine(profile.FullName, "TestPlugin_keep.log");
    File.WriteAllText(unrelated, "keep");
    Log.Open(root.FullName);
    Log.Flush();
    using (var reader = new StreamReader(File.Open(Log.Path!, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
        Require(Log.Folder == profile.FullName && reader.ReadToEnd().Contains("startup"), "Profile or startup log");
    Require(profile.GetFiles("*.log").Length == 6 && File.ReadAllText(unrelated) == "keep", "Log retention");

    var patch = Feature.Define("probe", f => f.Postfix(typeof(Probe), nameof(Probe.Tick), typeof(Probe), nameof(Probe.After)));
    Feature.InstallAll(new Harmony("hax.test.safety"));
    Require(patch.On, patch.OffReason ?? "Patch failed");
    Require(Harmony.GetPatchInfo(typeof(Probe).GetMethod(nameof(Probe.Tick))!).Finalizers.Count == 0, "Unexpected finalizer");
    try { Probe.Tick(true); throw new Exception("Game exception swallowed"); }
    catch (InvalidOperationException ex) when (ReferenceEquals(ex, Probe.Failure))
    {
        Require(ex.StackTrace!.Contains("Probe.Inner") && ex.StackTrace.Contains("Probe.Middle"), ex.ToString());
    }
    for (int i = 0; i < 4; i++) Probe.Tick(false);
    Require(patch.On, "Disabled too early");
    Probe.Tick(false);
    Require(!patch.On && patch.OffReason == "5 errors", "Plugin exception counter");
    Console.WriteLine($"PASS Harmony {typeof(Harmony).Assembly.GetName().Version}, original frames, circuit breaker, profile, log rotation");
}
finally
{
    Log.Close();
    root.Delete(recursive: true);
}

static class Probe
{
    public static readonly InvalidOperationException Failure = new("game failure");
    [MethodImpl(MethodImplOptions.NoInlining)] public static void Tick(bool fail) { if (fail) Middle(); }
    [MethodImpl(MethodImplOptions.NoInlining)] static void Middle() => Inner();
    [MethodImpl(MethodImplOptions.NoInlining)] static void Inner() => throw Failure;
    public static void After()
    {
        try { throw new InvalidOperationException("plugin failure"); }
        catch (Exception ex) { Feature.HookFailed(typeof(Probe), nameof(After), ex); }
    }
}
