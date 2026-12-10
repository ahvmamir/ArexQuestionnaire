using System.Net.Http.Json;
using System.Text.Json;

internal sealed class FarazDeliveryReports(HttpClient client, IConfiguration configuration)
{
    internal bool Enabled => configuration["Sms:Provider"] is "FarazSimple" or "FarazPattern" &&
        !string.IsNullOrWhiteSpace(configuration["Sms:ApiKey"]);

    internal async Task<string?> GetStatusAsync(long id, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"send_request/{id}/items");
            request.Headers.Add("Api-Key", configuration["Sms:ApiKey"]);
            request.Headers.Accept.ParseAdd("application/json");
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;

            var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            if (!body.TryGetProperty("data", out var items))
                return null;

            if (items.ValueKind == JsonValueKind.Object)
            {
                if (!items.TryGetProperty("records", out var records) &&
                    !items.TryGetProperty("items", out records) &&
                    !items.TryGetProperty("data", out records))
                    return null;
                items = records;
            }

            // Both Arex sends address exactly one recipient.
            if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() != 1)
                return null;
            var item = items[0];
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("status", out var status) ||
                status.ValueKind != JsonValueKind.String)
                return null;

            return status.GetString() switch
            {
                "not-started" or "in-queue" or "sent" or "delivered" or "send-failure" or
                    "delivery-failure" or "delivery-undetermined" or "system-error" or "blacklist" => status.GetString(),
                _ => null
            };
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested &&
            error is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    internal static string Display(string? status, long? gatewayId) => status switch
    {
        "not-started" or "in-queue" => "در صف فراز",
        "sent" => "ارسال‌شده، در انتظار تأیید تحویل",
        "delivered" => "تحویل‌شده",
        "send-failure" => "ارسال ناموفق",
        "delivery-failure" => "تحویل ناموفق",
        "delivery-undetermined" => "تحویل نامشخص",
        "system-error" => "خطای سرویس",
        "blacklist" => "شماره در فهرست مسدود",
        _ => gatewayId.HasValue ? "در انتظار استعلام" : "—"
    };
}
