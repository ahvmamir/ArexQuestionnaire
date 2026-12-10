using System.Net.Http.Json;
using System.Text.Json;

internal sealed class InvitationSms(HttpClient client, IConfiguration configuration, IWebHostEnvironment environment)
{
    internal async Task<(string Status, string? Preview)> SendAsync(string fullName, string phone, string token)
    {
        var path = $"/survey/{token}";
        var endpointValue = configuration["Sms:Endpoint"];
        if (environment.IsDevelopment() && string.IsNullOrWhiteSpace(endpointValue))
            return ("پیش‌نمایش", path);
        if (!Uri.TryCreate(endpointValue, UriKind.Absolute, out var endpoint) || endpoint.Scheme != "https" ||
            !Uri.TryCreate(configuration["PublicBaseUrl"], UriKind.Absolute, out var origin) ||
            origin.Scheme != "https" || origin.Query.Length > 0 || origin.Fragment.Length > 0 || origin.UserInfo.Length > 0)
            return ("تنظیمات ارسال ناقص", null);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            var link = origin.AbsoluteUri.TrimEnd('/') + path;
            var provider = configuration["Sms:Provider"];
            var faraz = provider is "FarazPattern" or "FarazSimple";
            if (faraz)
            {
                if (configuration["Sms:ApiKey"] is not { Length: > 0 } key ||
                    configuration["Sms:Sender"] is not { Length: > 0 } sender)
                    return ("تنظیمات ارسال ناقص", null);
                if (!request.Headers.TryAddWithoutValidation("Api-Key", key))
                    return ("تنظیمات ارسال ناقص", null);
                request.Headers.Accept.ParseAdd("application/json");
                if (provider == "FarazSimple")
                {
                    request.Content = JsonContent.Create(new
                    {
                        line_number = sender,
                        recipients = new[] { phone },
                        number_format = "english",
                        text = $"""
                            {fullName} عزیز خوشحالیم که به خانواده آرکس تیم پیوستید
                            آرکس تیم مسیری متفاوت برای اینده شغلی شما در نظر داره

                            برای تکمیل اطلاعات خود وارد لینک زیر بشید :
                            {link}
                            """
                    });
                }
                else
                {
                    if (configuration["Sms:PatternCode"] is not { Length: > 0 } code)
                        return ("تنظیمات ارسال ناقص", null);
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
                request.Content = JsonContent.Create(new { to = phone, message = SurveyContent.Invite + "\n" + link });
            }
            using var response = await client.SendAsync(request);
            if (!response.IsSuccessStatusCode)
                return ("خطای پنل", null);
            if (faraz)
            {
                var result = await response.Content.ReadFromJsonAsync<FarazResult>();
                if (result?.Status == "error")
                    return ("خطای پنل", null);
                if (result?.Status != "success" || result.Data is not > 0)
                    return ("نتیجه ارسال نامشخص", null);
            }
            return ("پذیرفته‌شده توسط پنل", null);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            return ("نتیجه ارسال نامشخص", null);
        }
    }

    private sealed record FarazResult(string? Status, long? Data);
}

