using System.Net.Http.Json;
using System.Text.Json;

internal sealed class InvitationSms(HttpClient client, IConfiguration configuration, IWebHostEnvironment environment)
{
    internal const string Preview = "پیش‌نمایش";
    internal const string Accepted = "پذیرفته‌شده توسط پنل";
    internal const string Unknown = "نتیجه ارسال نامشخص";
    private const string IncompleteConfiguration = "تنظیمات ارسال ناقص";
    private const string GatewayError = "خطای پنل";

    private bool IsPreview => environment.IsDevelopment() && string.IsNullOrWhiteSpace(configuration["Sms:Endpoint"]);

    internal async Task<(string Status, string? Preview)> SendAsync(string fullName, string phone, string token)
    {
        var path = $"/survey/{token}";
        if (IsPreview)
            return (Preview, path);
        if (!Uri.TryCreate(configuration["PublicBaseUrl"], UriKind.Absolute, out var origin) ||
            origin.Scheme != "https" || origin.Query.Length > 0 || origin.Fragment.Length > 0 || origin.UserInfo.Length > 0)
            return (IncompleteConfiguration, null);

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

    internal Task<string> SendCompletionAsync(string phone) =>
        IsPreview ? Task.FromResult(Preview) :
        SendMessageAsync(phone, SurveyContent.CompletionSms, SurveyContent.TelegramChannel, "Sms:CompletionPatternCode");

    private async Task<string> SendMessageAsync(string phone, string message, string link, string patternCodeKey)
    {
        if (!Uri.TryCreate(configuration["Sms:Endpoint"], UriKind.Absolute, out var endpoint) || endpoint.Scheme != "https")
            return IncompleteConfiguration;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            var provider = configuration["Sms:Provider"];
            var faraz = provider is "FarazPattern" or "FarazSimple";
            if (faraz)
            {
                if (configuration["Sms:ApiKey"] is not { Length: > 0 } key ||
                    configuration["Sms:Sender"] is not { Length: > 0 } sender)
                    return IncompleteConfiguration;
                if (!request.Headers.TryAddWithoutValidation("Api-Key", key))
                    return IncompleteConfiguration;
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
                        return IncompleteConfiguration;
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
            if (!response.IsSuccessStatusCode)
                return GatewayError;
            if (faraz)
            {
                var result = await response.Content.ReadFromJsonAsync<FarazResult>();
                if (result?.Status == "error")
                    return GatewayError;
                if (result?.Status != "success" || result.Data is not > 0)
                    return Unknown;
            }

            return Accepted;
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            return Unknown;
        }
    }

    private sealed record FarazResult(string? Status, long? Data);
}
