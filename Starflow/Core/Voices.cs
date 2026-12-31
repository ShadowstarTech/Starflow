namespace Starflow;

// Which voice Say Out Loud uses. Blank is the Windows one, which stays on this PC.
public static class Voices
{
    // The EdgeTTS plugin. It sounds better, but sends the text to Microsoft.
    public const string Edge = "edge";
    public const string EdgePlugin = "EdgeTTS.Dalamud";

    public static readonly string[] Keys = [string.Empty, Edge];
    public static readonly string[] Names = ["Windows Voice", "EdgeTTS (Online)"];
}
