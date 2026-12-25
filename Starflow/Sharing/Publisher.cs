using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;

namespace Starflow;

// Sends a flow to a Google Form, where it waits to be approved. Off the game thread, and only when you press Publish.
// The form takes answers from anyone, so there is no key here to keep.
public static class Publisher
{
    // The form's public ID, and the numbers of its questions. A blank Form turns Publish off.
    private static readonly string Form = "1FAIpQLSdy_xpVs_DIC_xNVohgLCyfYYzUT4pkkFUOEgjEw-mrsHw5Cg";
    private static readonly string NameEntry = "entry.202967157";
    private static readonly string AboutEntry = "entry.1421148416";
    private static readonly string CreditEntry = "entry.688935844";
    private static readonly string CodeEntry = "entry.2140812012";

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

    public static void Send(PublishForm.Draft draft, string credit)
    {
        if (Sending || !IsOpen) return;
        Sending = true;
        Sent = false;
        Message = string.Empty;
        var answers = new Dictionary<string, string>
        {
            [NameEntry] = draft.Name,
            [AboutEntry] = draft.About,
            [CreditEntry] = credit.Trim(),
            [CodeEntry] = Share.Code(draft.Flows, out _),
        };
        _ = Task.Run(async () =>
        {
            try
            {
                using var content = new FormUrlEncodedContent(answers);
                using var response = await Client.PostAsync($"https://docs.google.com/forms/d/e/{Form}/formResponse", content).ConfigureAwait(false);
                Sent = PublishForm.Accepted((int)response.StatusCode, response.RequestMessage?.RequestUri);
                Message = Sent ? "Sent. Once it's approved, it shows in Shared Flows." : "Publishing is closed right now, so your flow wasn't sent. Try again later.";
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
