using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Starflow;

// Plays your own sound files through Windows' media player, on a thread of its own, so the game does not wait on
// a disk. Only you hear them. The thread goes away once nothing is playing.
internal static class SoundFiles
{
    private const int AtOnce = 4;
    private static readonly object gate = new();
    private static readonly Queue<(string Path, int Volume)> waiting = new();
    private static readonly Dictionary<string, string> problems = new(StringComparer.OrdinalIgnoreCase);
    private static Thread? worker;
    private static bool silence, closed;

    public static bool Play(string path, int volume, out string error)
    {
        path = (path ?? string.Empty).Trim();
        error = Sounds.Problem(path) ?? string.Empty;
        if (error.Length > 0) return false;
        lock (gate)
        {
            if (closed) return false;
            if (waiting.Count >= AtOnce)
            {
                error = "Too many sounds at once, so this one was skipped.";
                return false;
            }
            problems.Remove(path);
            waiting.Enqueue((path, Math.Clamp(volume, 0, 100)));
            if (worker is not null) return true;
            worker = new Thread(Work) { IsBackground = true, Name = "Starflow sounds" };
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }
        return true;
    }

    // What went wrong the last time this file was played, or null.
    public static string? Problem(string path)
    {
        lock (gate) return problems.GetValueOrDefault((path ?? string.Empty).Trim());
    }

    public static void Quiet()
    {
        lock (gate)
        {
            waiting.Clear();
            silence = true;
        }
    }

    // The thread has to be gone before Starflow is.
    public static void Close()
    {
        Thread? last;
        lock (gate)
        {
            closed = silence = true;
            waiting.Clear();
            last = worker;
        }
        last?.Join(TimeSpan.FromSeconds(3));
    }

    private static void Work()
    {
        var playing = new List<string>();
        var count = 0;
        while (true)
        {
            // Windows keeps a hidden window here while a sound plays, and it wants its messages read.
            while (PeekMessage(out var message, 0, 0, 0, 1)) DispatchMessage(ref message);

            (string Path, int Volume)? next = null;
            bool stop;
            lock (gate)
            {
                stop = silence;
                silence = false;
                if (!stop && playing.Count < AtOnce && waiting.Count > 0) next = waiting.Dequeue();
                if (next is null && (stop || playing.Count == 0) && waiting.Count == 0)
                {
                    foreach (var name in playing) Tell($"close {name}");
                    worker = null;
                    return;
                }
            }
            try
            {
                playing.RemoveAll(name =>
                {
                    if (!stop && Ask($"status {name} mode") == "playing") return false;
                    Tell($"close {name}");
                    return true;
                });
                if (next is { } job)
                {
                    var name = "starflow" + ++count;
                    if (Open(job.Path, job.Volume, name) is { } wrong)
                        lock (gate) problems[job.Path] = wrong;
                    else playing.Add(name);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.Warning(ex, "A sound file could not be played");
            }
            Thread.Sleep(30);
        }
    }

    private static string? Open(string path, int volume, string name)
    {
        if (!File.Exists(path)) return "The file is not there any more.";
        if (Tell($"open \"{path}\" type mpegvideo alias {name}") is { } wrong) return wrong;
        Tell($"setaudio {name} volume to {volume * 10}");
        if (Tell($"play {name}") is not { } silent) return null;
        Tell($"close {name}");
        return silent;
    }

    private static string? Tell(string command)
    {
        var code = mciSendString(command, null, 0, 0);
        if (code == 0) return null;
        var text = new StringBuilder(256);
        return mciGetErrorString(code, text, text.Capacity) && text.Length > 0 ? "Windows says: " + text : $"Windows could not play it ({code}).";
    }

    private static string Ask(string command)
    {
        var text = new StringBuilder(128);
        return mciSendString(command, text, text.Capacity, 0) == 0 ? text.ToString() : string.Empty;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nint W, L;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "mciSendStringW")]
    private static extern int mciSendString(string command, StringBuilder? answer, int length, nint callback);

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "mciGetErrorStringW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool mciGetErrorString(int code, StringBuilder text, int length);

    [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out Message message, nint window, uint first, uint last, uint remove);

    [DllImport("user32.dll", EntryPoint = "DispatchMessageW")]
    private static extern nint DispatchMessage(ref Message message);
}
