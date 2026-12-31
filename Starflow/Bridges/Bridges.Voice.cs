namespace Starflow;

internal static partial class Bridges
{
    public static bool HasEdge => PluginLoaded(Voices.EdgePlugin);

    // Volume and voice are EdgeTTS's own settings.
    public static bool SayWithEdge(string text) => HasEdge && Act("EdgeTTS.Speak", text, out _);
}
