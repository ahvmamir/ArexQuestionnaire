using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

internal sealed record SmsResult(string Status, int? HttpStatus = null, long? GatewayId = null, string? GatewayMessage = null);

internal sealed class InvitationSms(HttpClient client, IConfiguration configuration, IWebHostEnvironment environment)
{
    internal const string Preview = "پیش‌نمایش";
    internal const string Accepted = "پذیرفته‌شده توسط پنل";
    internal const string Unknown = "نتیجه ارسال نامشخص";
    private const string IncompleteConfiguration = "تنظیمات ارسال ناقص";
    private const string GatewayError = "خطای پنل";

    private bool IsPreview => environment.IsDevelopment() && string.IsNullOrWhiteSpace(configuration["Sms:Endpoint"]);

    internal async Task<(SmsResult Result, string? Preview)> SendAsync(string fullName, string phone, string token)
    {
        var path = $"/survey/{token}";
        if (IsPreview)
            return (new(Preview), path);
        if (!Uri.TryCreate(configuration["PublicBaseUrl"], UriKind.Absolute, out var origin) ||
            origin.Scheme != "https" || origin.Query.Length > 0 || origin.Fragment.Length > 0 || origin.UserInfo.Length > 0)
            return (new(IncompleteConfiguration), null);

        var link = origin.AbsoluteUri.TrimEnd('/') + path;
        var message = configuration["Sms:Provider"] == "FarazSimple"
            ? $"""
                {fullName} عزیز خوشحالیم که به خانواده آرکس تیم پیوستید
                آرکس تیم مسیری متفاوت برای اینده شغلی شما در نظر داره

                برای تکمیل اطلاعات خود وارد لینک زیر بشید :
                {link}
                """
            : SurveyContent.Invite + "\n" + link;
        return (await SendMessageAsync(phone, message, link, "Sms:PatternCode"), null);
    }

    internal Task<SmsResult> SendCompletionAsync(string phone) =>
        IsPreview ? Task.FromResult(new SmsResult(Preview)) :
        SendMessageAsync(phone, SurveyContent.CompletionSms, SurveyContent.TelegramChannel, "Sms:CompletionPatternCode");

    private async Task<SmsResult> SendMessageAsync(string phone, string message, string link, string patternCodeKey)
    {
        if (!Uri.TryCreate(configuration["Sms:Endpoint"], UriKind.Absolute, out var endpoint) || endpoint.Scheme != "https")
            return new(IncompleteConfiguration);

        int? httpStatus = null;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            var provider = configuration["Sms:Provider"];
            var faraz = provider is "FarazPattern" or "FarazSimple";
            if (faraz)
            {
                if (configuration["Sms:ApiKey"] is not { Length: > 0 } key ||
                    configuration["Sms:Sender"] is not { Length: > 0 } sender)
                    return new(IncompleteConfiguration);
                if (!request.Headers.TryAddWithoutValidation("Api-Key", key))
                    return new(IncompleteConfiguration);
                request.Headers.Accept.ParseAdd("application/json");
                if (provider == "FarazSimple")
                    request.Content = JsonContent.Create(new
                    {
                        line_number = sender,
                        recipients = new[] { phone },
                        number_format = "english",
                        text = message
                    });
                else
                {
                    if (configuration[patternCodeKey] is not { Length: > 0 } code)
                        return new(IncompleteConfiguration);
                    request.Content = JsonContent.Create(new
                    {
                        code,
                        attributes = new Dictionary<string, string> { [configuration["Sms:LinkVariable"] ?? "link"] = link },
                        recipient = phone,
                        line_number = sender,
                        number_format = "english"
                    });
                }
            }
            else
            {
                if (configuration["Sms:BearerToken"] is { Length: > 0 } secret)
                    request.Headers.Authorization = new("Bearer", secret);
                request.Content = JsonContent.Create(new { to = phone, message });
            }

            using var response = await client.SendAsync(request);
            httpStatus = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
                return new(GatewayError, httpStatus, GatewayMessage: faraz ? await ReadErrorAsync(response.Content) : null);
            if (faraz)
            {
                var body = await response.Content.ReadFromJsonAsync<JsonElement>();
                var status = Field(body, "status");
                var statusValue = status.ValueKind == JsonValueKind.String ? status.GetString() : null;
                if (statusValue == "error")
                    return new(GatewayError, httpStatus, GatewayMessage: CleanError(Field(body, "messages")));

                var data = Field(body, "data");
                var id = data.ValueKind == JsonValueKind.Object ? Field(data, "id") : data;
                if (statusValue == "success" && id.ValueKind == JsonValueKind.Number &&
                    id.TryGetInt64(out var gatewayId) && gatewayId > 0)
                    return new(Accepted, httpStatus, gatewayId);

                return new(Unknown, httpStatus, GatewayMessage: $"ساختار پاسخ فراز: {DescribeShape(body)}");
            }

            return new(Accepted, httpStatus);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            return new(Unknown, httpStatus, GatewayMessage: error switch
            {
                JsonException => "پاسخ فراز به شکل JSON خوانده نشد.",
                TaskCanceledException => "مهلت دریافت پاسخ فراز تمام شد.",
                _ => "پاسخ فراز دریافت یا خوانده نشد."
            });
        }
    }

    private async Task<string?> ReadErrorAsync(HttpContent content)
    {
        try
        {
            var body = await content.ReadFromJsonAsync<JsonElement>();
            return CleanError(Field(body, "messages"));
        }
        catch (Exception error) when (error is JsonException or NotSupportedException or HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    private string? CleanError(JsonElement messages)
    {
        var message = messages.ValueKind == JsonValueKind.String ? messages.GetString() : null;
        if (string.IsNullOrWhiteSpace(message))
            return null;

        foreach (var setting in new[] { "Sms:ApiKey", "Sms:BearerToken" })
            if (configuration[setting] is { Length: > 0 } secret)
                message = message.Replace(secret, "[redacted]", StringComparison.OrdinalIgnoreCase);
        message = Regex.Replace(message, @"https?://\S+|\+?\p{Nd}{8,}", "[redacted]", RegexOptions.IgnoreCase);
        message = Regex.Replace(message, @"[\p{Cc}\p{Cf}]", " ").Trim();
        return message.Length <= 300 ? message : message[..300];
    }

    private static JsonElement Field(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object)
            foreach (var property in element.EnumerateObject())
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return property.Value;
        return default;
    }

    private static readonly HashSet<string> DiagnosticFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "status", "success", "data", "messages", "message", "code", "error", "errors",
        "id", "ids", "request_id", "requestId", "send_request_id", "sendRequestId",
        "message_id", "messageId", "send_id", "sendId", "tracking_id", "trackingId",
        "result", "records", "items"
    };

    private static string DescribeShape(JsonElement element, int depth = 0)
    {
        if (depth >= 3)
            return element.ValueKind.ToString();

        if (element.ValueKind == JsonValueKind.Array)
            return element.GetArrayLength() == 0 ? "[]" : $"[{DescribeShape(element[0], depth + 1)}]";

        if (element.ValueKind != JsonValueKind.Object)
            return element.ValueKind.ToString();

        var properties = element.EnumerateObject().Take(8).Select(property =>
            $"{(DiagnosticFields.Contains(property.Name) ? property.Name : "?")}: {DescribeShape(property.Value, depth + 1)}");
        var shape = "{" + string.Join(", ", properties) + "}";
        return shape.Length <= 270 ? shape : shape[..270] + "…";
    }
}
