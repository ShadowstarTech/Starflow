using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace Starflow;

// Sends a flow to be looked at, off the game thread. Only runs when you press Publish.
public static class Publisher
{
    public const string Host = "flow.xiv.run";

    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static bool Sending { get; private set; }
    public static bool Sent { get; private set; }
    public static string Message { get; private set; } = string.Empty;

    public static void Clear()
    {
        if (Sending) return;
        Sent = false;
        Message = string.Empty;
    }

    public static void Send(string body)
    {
        if (Sending) return;
        Sending = true;
        Sent = false;
        Message = string.Empty;
        _ = Task.Run(async () =>
        {
            try
            {
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                using var response = await Client.PostAsync($"https://{Host}/submit", content).ConfigureAwait(false);
                var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                Message = PublishForm.TryAnswer(text, out var ok, out var message) ? message : $"{Host} answered with an error ({(int)response.StatusCode}). Try again later.";
                Sent = ok && response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                Plugin.Log.Warning(ex, "Publish failed");
                Message = $"Could not reach {Host}. Your flow wasn't sent; try again later.";
            }
            finally
            {
                Sending = false;
            }
        });
    }
}
