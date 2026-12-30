using System;
using System.Collections.Generic;
using System.Linq;

namespace Starflow;

// The songs for tonight, and which one is on. No Dalamud types, so it can be tested.
[Serializable]
public sealed class SetList
{
    public const int Most = 200, NameMax = 80;
    public const string Next = "next", Back = "back", Start = "start", Stop = "stop";
    public static readonly string[] Keys = [Next, Back, Start, Stop];
    public static readonly string[] Names = ["Next Song", "Song Before", "Start from the Top", "End the Set"];

    public List<string> Songs { get; set; } = [];
    // -1 while the set hasn't started.
    public int At { get; set; } = -1;
    public DateTime Changed { get; set; }

    [Newtonsoft.Json.JsonIgnore] public bool On => At >= 0 && At < Songs.Count;
    [Newtonsoft.Json.JsonIgnore] public string Song => On ? Songs[At] : string.Empty;
    [Newtonsoft.Json.JsonIgnore] public string After => On && At + 1 < Songs.Count ? Songs[At + 1] : string.Empty;

    // Next before the set started is the first song. Next on the last song ends it.
    public bool Step(string? what, DateTime now)
    {
        var to = what switch
        {
            Back => Math.Max(On ? 0 : -1, At - 1),
            Start => Songs.Count > 0 ? 0 : -1,
            Stop => -1,
            _ => On ? At + 1 : 0,
        };
        if (to >= Songs.Count) to = -1;
        if (to == At && what != Start) return false;
        (At, Changed) = (to, now);
        return true;
    }

    public void Add(string? text)
    {
        foreach (var song in (text ?? string.Empty).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(Most - Songs.Count))
            Songs.Add(song.Length > NameMax ? song[..NameMax] : song);
    }

    // Keeps the song that is on when the list around it changes.
    public void Remove(int index)
    {
        if (index < 0 || index >= Songs.Count) return;
        Songs.RemoveAt(index);
        if (index < At || At >= Songs.Count) At--;
    }

    public void Move(int index, int by)
    {
        var to = index + by;
        if (index < 0 || to < 0 || index >= Songs.Count || to >= Songs.Count) return;
        (Songs[index], Songs[to]) = (Songs[to], Songs[index]);
        if (At == index) At = to;
        else if (At == to) At = index;
    }

    public string Say(DateTime now) => On ? $"{At + 1} of {Songs.Count}: {Song}" : Songs.Count == 0 ? "no songs yet" : "the set hasn't started";
}
