using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace Starflow;

// Sends a flow to a Google Form, where it waits to be approved. Off the game thread, and only when you press Publish.
// The form takes answers from anyone, so there is no key here to keep.
public static class Publisher
{
    // Blank until the form is made. The entry numbers are the form's questions.
    private static readonly string Form = string.Empty;
    private static readonly string NameEntry = string.Empty;
    private static readonly string AboutEntry = string.Empty;
    private static readonly string CreditEntry = string.Empty;
    private static readonly string CodeEntry = string.Empty;

    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static bool IsOpen => Form.Length > 0;
    public static bool Sending { get; private set; }
    public static bool Sent { get; private set; }
    public static string Message { get; private set; } = string.Empty;

    public static void Clear()
    {
        if (Sending) return;
        Sent = false;
        Message = string.Empty;
    }

    public static void Send(FlowItem flow, string credit)
    {
        if (Sending || !IsOpen) return;
        Sending = true;
        Sent = false;
        Message = string.Empty;
        var answers = new Dictionary<string, string>
        {
            [NameEntry] = flow.Name,
            [AboutEntry] = flow.Notes,
            [CreditEntry] = credit.Trim(),
            [CodeEntry] = Share.Code([flow], out _),
        };
        _ = Task.Run(async () =>
        {
            try
            {
                using var content = new FormUrlEncodedContent(answers);
                using var response = await Client.PostAsync($"https://docs.google.com/forms/d/e/{Form}/formResponse", content).ConfigureAwait(false);
                Sent = PublishForm.Accepted((int)response.StatusCode, response.RequestMessage?.RequestUri);
                Message = Sent ? "Sent. Once it's approved, it shows in Shared flows." : "Publishing is closed right now, so your flow wasn't sent. Try again later.";
            }
            catch (Exception ex)
            {
                Plugin.Log.Warning(ex, "Publish failed");
                Message = "Could not reach the form, so your flow wasn't sent. Try again later.";
            }
            finally
            {
                Sending = false;
            }
        });
    }
}
