using System;
using System.Collections.Concurrent;
using System.Threading;

namespace Starflow;

// Say out loud: Windows speech on its own thread, so the game never waits on it. Only you hear it.
// Where Windows speech is missing (some Linux and Mac setups), Say returns false and the card plays a sound instead.
internal static class Speech
{
    private static readonly BlockingCollection<(string Text, int Volume)> queue = new(8);
    private static Thread? worker;
    private static volatile bool broken;

    public static bool Available => !broken && Type.GetTypeFromProgID("SAPI.SpVoice") is not null;

    public static bool Say(string text, int volume, out string error)
    {
        error = string.Empty;
        if (broken)
        {
            error = "Windows speech is not available here.";
            return false;
        }
        if (Type.GetTypeFromProgID("SAPI.SpVoice") is null)
        {
            broken = true;
            error = "Windows speech is not available here.";
            return false;
        }
        if (worker is null)
        {
            worker = new Thread(Run) { IsBackground = true, Name = "Starflow speech" };
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }
        if (!queue.TryAdd((text, Math.Clamp(volume, 0, 100))))
        {
            error = "Still speaking; this line was skipped.";
            return false;
        }
        return true;
    }

    public static void Stop()
    {
        queue.CompleteAdding();
        worker = null;
    }

    private static void Run()
    {
        dynamic? voice = null;
        try
        {
            voice = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice")!);
            foreach (var (text, volume) in queue.GetConsumingEnumerable())
            {
                voice!.Volume = volume;
                voice.Speak(text, 0);
            }
        }
        catch (Exception ex)
        {
            broken = true;
            Plugin.Log.Warning(ex, "Speech stopped");
        }
    }
}
