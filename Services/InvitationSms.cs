using System.Net.Http.Json;

internal sealed class InvitationSms(HttpClient client, IConfiguration configuration, IWebHostEnvironment environment)
{
    internal async Task<(string Status, string? Preview)> SendAsync(string phone, string token)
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
            if (configuration["Sms:Provider"] == "FarazPattern")
            {
                if (configuration["Sms:ApiKey"] is not { Length: > 0 } key ||
                    configuration["Sms:Sender"] is not { Length: > 0 } sender ||
                    configuration["Sms:PatternCode"] is not { Length: > 0 } code)
                    return ("تنظیمات ارسال ناقص", null);
                if (!request.Headers.TryAddWithoutValidation("Authorization", key))
                    return ("تنظیمات ارسال ناقص", null);
                request.Content = JsonContent.Create(new
                {
                    sending_type = "pattern",
                    from_number = sender,
                    code,
                    recipients = new[] { "+98" + phone[1..] },
                    @params = new Dictionary<string, string> { [configuration["Sms:LinkVariable"] ?? "link"] = link }
                });
            }
            else
            {
                if (configuration["Sms:BearerToken"] is { Length: > 0 } secret)
                    request.Headers.Authorization = new("Bearer", secret);
                request.Content = JsonContent.Create(new { to = phone, message = SurveyContent.Invite + "\n" + link });
            }
            using var response = await client.SendAsync(request);
            return (response.IsSuccessStatusCode ? "پذیرفته‌شده توسط پنل" : "خطای پنل", null);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            return ("نتیجه ارسال نامشخص", null);
        }
    }
}

