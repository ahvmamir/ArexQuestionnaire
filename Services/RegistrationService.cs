using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

internal sealed record RegisterInput(string? FirstName, string? LastName, string? PhoneNumber);
internal sealed record CompleteInput(int BirthYear, string? FieldOfStudy, string? EducationLevel, string? Job,
    string? FinancialMarketInterest, string? AvailableDevice, string? DailyLearningTime,
    string? FinancialMarketFamiliarity, string? Motivation, string? MonthlyIncome)
{
    internal string?[] Choices => [FinancialMarketInterest, AvailableDevice, DailyLearningTime,
        FinancialMarketFamiliarity, Motivation, MonthlyIncome];
}
internal sealed record InvitationState(bool Completed, DateTime Expires, int? QuestionnaireId, string FullName);
internal sealed record InvitationResult(int Id, string Delivery, string? Preview);
internal sealed record SmsDiagnostics(string? Request, string? Delivery, long? GatewayId,
    DateTime? AttemptedAt, DateTime? CheckedAt, int? HttpStatus, string? GatewayMessage);
internal sealed record ParticipantSummary(int Id, string FullName, string Phone, DateTime Expires, string Delivery, bool Completed, int? EmployeeId)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public SmsDiagnostics? InvitationSms { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public SmsDiagnostics? CompletionSms { get; init; }

    internal bool CanRetry => !Completed && (Expires <= DateTime.UtcNow || Delivery is
        "پیش‌نمایش" or "خطای پنل" or "نتیجه ارسال نامشخص" or "تنظیمات ارسال ناقص" ||
        Delivery == RegistrationService.Pending && Expires <= DateTime.UtcNow.AddDays(7).AddMinutes(-1));
}
internal sealed record ParticipantReport(int Id, string FullName, string? FirstName, string? LastName,
    string PhoneNumber, int BirthYear, string FieldOfStudy, string EducationLevel, string Job,
    string[] Choices, DateTime? CompletedAt, int? QuestionnaireId);
internal enum Submission { Saved, Invalid, Missing, Expired, Completed }

internal sealed class RegistrationService(SurveyDb db, InvitationSms sms, CompletionSmsWorker completionSms)
{
    internal const string Pending = "در انتظار ارسال";

    internal async Task<(int Status, InvitationResult? Result)> RegisterAsync(RegisterInput input, int? employeeId = null, bool legacyApi = false)
    {
        var first = input.FirstName?.Trim();
        var last = input.LastName?.Trim();
        var phone = Digits(input.PhoneNumber?.Trim() ?? "");
        if (!Regex.IsMatch(phone, @"^09[0-9]{9}$") ||
            (!ValidText(first, 100) || !ValidText(last, 100)))
            return (400, null);

        var version = await Questionnaires.Active(db);
        if (legacyApi && version is { Id: > 0 }) return (422, null);
        if (legacyApi) version = null;
        var token = NewToken();
        var person = new Participant
        {
            FirstName = first,
            LastName = last,
            FullName = $"{first} {last}",
            Phone = phone,
            EmployeeId = employeeId,
            QuestionnaireId = version?.Id,
            TokenHash = Hash(token),
            Expires = DateTime.UtcNow.AddDays(7),
            Delivery = Pending
        };
        db.Add(person);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException error) when (error.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 2067 })
        { return (409, null); }
        return (201, await DeliverAsync(person.Id, person.FullName, phone, token));
    }

    internal async Task<InvitationResult?> RetryAsync(int id, int? employeeId = null)
    {
        var person = await db.Participants.AsNoTracking().Where(row => row.Id == id && (employeeId == null || row.EmployeeId == employeeId) && row.Response == null)
            .Select(row => new { row.FullName, row.Phone, row.TokenHash, row.Expires, row.Delivery }).SingleOrDefaultAsync();
        if (person is null || !new ParticipantSummary(id, "", person.Phone, person.Expires, person.Delivery, false, employeeId).CanRetry)
            return null;

        var token = NewToken();
        var hash = Hash(token);
        var expires = DateTime.UtcNow.AddDays(7);
        var changed = await db.Participants.Where(row => row.Id == id && (employeeId == null || row.EmployeeId == employeeId) && row.Response == null && row.TokenHash == person.TokenHash)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.TokenHash, hash)
                .SetProperty(row => row.Expires, expires).SetProperty(row => row.Delivery, Pending)
                .SetProperty(row => row.InvitationSmsGatewayId, (long?)null)
                .SetProperty(row => row.InvitationSmsAttemptedAt, (DateTime?)null)
                .SetProperty(row => row.InvitationSmsHttpStatus, (int?)null)
                .SetProperty(row => row.InvitationSmsGatewayMessage, (string?)null)
                .SetProperty(row => row.InvitationSmsDeliveryStatus, (string?)null)
                .SetProperty(row => row.InvitationSmsCheckedAt, (DateTime?)null));
        return changed == 1 ? await DeliverAsync(id, person.FullName, person.Phone, token) : null;
    }

    private async Task<InvitationResult> DeliverAsync(int id, string fullName, string phone, string token)
    {
        var attemptedAt = DateTime.UtcNow;
        var (result, preview) = await sms.SendAsync(fullName, phone, token);
        var hash = Hash(token);
        await db.Participants.Where(row => row.Id == id && row.TokenHash == hash)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Delivery, result.Status)
                .SetProperty(row => row.InvitationSmsGatewayId, result.GatewayId)
                .SetProperty(row => row.InvitationSmsAttemptedAt, attemptedAt)
                .SetProperty(row => row.InvitationSmsHttpStatus, result.HttpStatus)
                .SetProperty(row => row.InvitationSmsGatewayMessage, result.GatewayMessage));
        return new(id, result.Status, preview);
    }

    internal Task<List<ParticipantSummary>> ListAsync(int? employeeId = null) => db.Participants.AsNoTracking()
        .Where(row => employeeId == null || row.EmployeeId == employeeId).OrderByDescending(row => row.Id)
        .Select(row => new ParticipantSummary(row.Id, row.FullName, row.Phone, row.Expires, row.Delivery, row.Response != null, row.EmployeeId)
        {
            InvitationSms = new(row.Delivery, row.InvitationSmsDeliveryStatus, row.InvitationSmsGatewayId,
                row.InvitationSmsAttemptedAt, row.InvitationSmsCheckedAt, row.InvitationSmsHttpStatus, row.InvitationSmsGatewayMessage),
            CompletionSms = row.Response == null ? null : new(row.Response.CompletionSmsStatus, row.Response.CompletionSmsDeliveryStatus,
                row.Response.CompletionSmsGatewayId, row.Response.CompletionSmsAttemptedAt, row.Response.CompletionSmsCheckedAt,
                row.Response.CompletionSmsHttpStatus, row.Response.CompletionSmsGatewayMessage)
        })
        .ToListAsync();

    internal Task<InvitationState?> InvitationAsync(string token)
    {
        var hash = Hash(token);
        return db.Participants.AsNoTracking().Where(row => row.TokenHash == hash)
            .Select(row => new InvitationState(row.Response != null, row.Expires, row.QuestionnaireId, row.FullName)).SingleOrDefaultAsync();
    }

    internal async Task<Submission> CompleteAsync(string token, CompleteInput input, string?[]? selections = null)
    {
        var state = await InvitationAsync(token);
        if (state is null) return Submission.Missing;
        if (state.Expires <= DateTime.UtcNow) return Submission.Expired;
        if (state.Completed) return Submission.Completed;
        var currentYear = CurrentBirthYear;
        var major = input.FieldOfStudy?.Trim();
        var degree = input.EducationLevel?.Trim();
        var job = input.Job?.Trim();
        if (selections is null && state.QuestionnaireId is not null) return Submission.Invalid;
        var choices = selections ?? input.Choices;
        var questions = await Questionnaires.ForInvitation(db, state.QuestionnaireId);
        if (input.BirthYear < currentYear - 120 || input.BirthYear > currentYear ||
            !ValidText(major, 150) || !ValidText(degree, 120) || !ValidText(job, 150) ||
            choices.Length != questions.Length ||
            choices.Where((choice, index) => !questions[index].Options.Any(option => option.Code == choice)).Any())
            return Submission.Invalid;

        var hash = Hash(token);
        var now = DateTime.UtcNow;
        var answers = string.Join(",", choices);
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO SurveyResponses (ParticipantId, BirthYear, Major, Degree, Job, Answers, CompletedAt, CompletionSmsStatus)
            SELECT Id, {input.BirthYear}, {major}, {degree}, {job}, {answers}, {now}, {Pending}
            FROM Participants WHERE TokenHash = {hash} AND Expires > {now}
            ON CONFLICT (ParticipantId) DO NOTHING
            """);
        if (inserted == 1)
        {
            completionSms.Notify();
            return Submission.Saved;
        }
        var latest = await InvitationAsync(token);
        return latest is null ? Submission.Missing : latest.Completed ? Submission.Completed : Submission.Expired;
    }

    internal async Task<ParticipantReport[]> ReportAsync(int? id = null)
    {
        var rows = await db.Participants.AsNoTracking().Where(row => row.Response != null && (id == null || row.Id == id))
            .Include(row => row.Response).OrderBy(row => row.Id).ToListAsync();
        return rows.Select(row =>
        {
            var response = row.Response!;
            return new ParticipantReport(row.Id, row.FullName, row.FirstName, row.LastName, row.Phone,
                response.BirthYear, response.Major, response.Degree, response.Job,
                row.QuestionnaireId is null ? SurveyContent.Decode(response.Answers) : response.Answers.Split(','), response.CompletedAt, row.QuestionnaireId);
        }).ToArray();
    }

    private static bool ValidText(string? value, int max) => value is { Length: > 0 } && value.Length <= max;
    internal static int CurrentBirthYear => new PersianCalendar().GetYear(DateTime.Today);
    private static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    internal static string Digits(string value) => string.Concat(value.Select(c => c switch
    {
        >= '\u06f0' and <= '\u06f9' => (char)('0' + c - '\u06f0'),
        >= '\u0660' and <= '\u0669' => (char)('0' + c - '\u0660'),
        _ => c
    }));
}




