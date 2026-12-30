using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Starflow;

// Gets Starflow's code ready to run in the background, right after it loads. Without this, the first check and the first look at a window
// do that work while the game waits. Windows and checks hold off until it is done, or for a few seconds at most.
internal static class WarmUp
{
    private const int LongestMs = 6000;
    private static readonly long Since = Environment.TickCount64;
    private static int left = 2;

    public static bool Ready => Volatile.Read(ref left) <= 0 || Environment.TickCount64 - Since > LongestMs;
    public static long TookMs { get; private set; }

    public static void Start()
    {
        _ = Task.Run(() => Prepare(t => t.Namespace == "Starflow.Windows"));
        _ = Task.Run(() => Prepare(t => t.Namespace == "Starflow"));
    }

    private static void Prepare(Func<Type, bool> which)
    {
        try
        {
            foreach (var type in typeof(WarmUp).Assembly.GetTypes().Where(t => which(t) && !t.ContainsGenericParameters))
            {
                foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (method.IsAbstract || method.ContainsGenericParameters) continue;
                    try { RuntimeHelpers.PrepareMethod(method.MethodHandle); }
                    catch (Exception ex) { Plugin.Log.Verbose(ex, "{Method} wasn't made ready early", method.Name); }
                }
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "Starflow's code wasn't made ready early");
        }
        finally
        {
            if (Interlocked.Decrement(ref left) == 0) TookMs = Environment.TickCount64 - Since;
        }
    }
}
