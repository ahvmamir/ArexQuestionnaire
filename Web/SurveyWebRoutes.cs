using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using static WebPages;

internal static partial class WebRoutes
{
    private static partial void MapSurvey(WebApplication app)
    {
        app.MapGet("/participants/new", (HttpContext context, IAntiforgery csrf) => RegistrationPage(context, csrf)).RequireAuthorization();
        app.MapGet("/participants", List).RequireAuthorization();
        app.MapGet("/participants/{id:int}", StudentDetails).RequireAuthorization();
        app.MapPost("/participants", Register).RequireAuthorization();
        app.MapPost("/participants/{id:int}/invite", Retry).RequireAuthorization();
        app.MapGet("/survey/{token}", Open);
        app.MapPost("/survey/{token}", Complete);

    }

    private static async Task<IResult> List(HttpContext context, IAntiforgery csrf, RegistrationService service)
    {
        var query = context.Request.Query;
        var search = RegistrationService.Digits(query["q"].ToString().Trim());
        var filter = query["status"].ToString();
        var records = (await service.ListAsync()).Where(row =>
            (search.Length == 0 || row.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) || row.Phone.Contains(search)) &&
            (filter.Length == 0 || filter == Status(row))).ToArray();
        var rows = string.Concat(records.Select(person =>
        {
            var retry = person.CanRetry
                ? Form(csrf, context, $"/participants/{person.Id}/invite", "", "صدور دعوتنامه مجدد")
                : "";
            var state = person.Completed ? "تکمیل شده" : person.Expires <= DateTime.UtcNow ? "منقضی" : "در انتظار پاسخ";
            var rowAction = RowAction($"/participants/{person.Id}", $"جزئیات {person.FullName}");
            return $"""
                <tr{rowAction}>
                    <td><span class="student-name"><span class="student-avatar" data-icon="account" aria-hidden="true"></span>{E(person.FullName)}</span></td>
                    <td class="phone-cell"><bdi dir="ltr">{E(person.Phone)}</bdi></td>
                    <td><span class="status" data-state="{Status(person)}">{state}</span></td>
                    <td>{E(SmsStatus(person.InvitationSms))}</td>
                    <td>{E(SmsStatus(person.CompletionSms))}</td>
                    <td><div class="row-actions">{retry}</div></td>
                </tr>
                """;
        }));

        if (rows.Length == 0) rows = "<tr><td class='empty' colspan='6'>دانشجویی برای نمایش پیدا نشد.</td></tr>";
        const string title = "سوابق ثبت";
        var filters = Filters("/participants", query["q"], filter,
            [("completed", "پاسخ داده‌شده"), ("pending", "در انتظار پاسخ"), ("expired", "منقضی")]);
        var body = $"""
            <section class="students-card" aria-labelledby="students-title">
                <header class="students-heading">
                    <span class="students-heading-icon" data-icon="list" aria-hidden="true"></span>
                    <div><h1 id="students-title">{title}</h1><p>{records.Length} دانشجو</p></div>
                </header>
                {filters}
                <div class="table" role="region" aria-label="جدول دانشجوها" tabindex="0">
                    <table>
                        <thead>
                            <tr>
                                <th scope="col">نام</th>
                                <th scope="col">موبایل</th>
                                <th scope="col">پرسشنامه</th>
                                <th scope="col">پیامک دعوت</th>
                                <th scope="col">پیامک تکمیل</th>
                                <th scope="col">عملیات</th>
                            </tr>
                        </thead>
                        <tbody>{rows}</tbody>
                    </table>
                </div>
            </section>
            """;
        return Panel(context, csrf, title, body, showHeading: false);
    }

    private static string SmsStatus(SmsDiagnostics? report) =>
        report?.Delivery is null ? report?.Request ?? "ارسال ثبت نشده" : FarazDeliveryReports.Display(report.Delivery, report.GatewayId);

    private static string SmsReport(string title, SmsDiagnostics? report) => $"""
        {title}
        نتیجهٔ درخواست: {report?.Request ?? "ارسال ثبت نشده"}
        وضعیت تحویل: {FarazDeliveryReports.Display(report?.Delivery, report?.GatewayId)}
        شناسهٔ فراز: {report?.GatewayId?.ToString() ?? "—"}
        کد HTTP: {report?.HttpStatus?.ToString() ?? "—"}
        پیغام فراز: {report?.GatewayMessage ?? "—"}
        زمان تلاش (UTC): {report?.AttemptedAt:yyyy-MM-dd HH:mm:ss}
        آخرین استعلام (UTC): {report?.CheckedAt:yyyy-MM-dd HH:mm:ss}
        """;

    private static async Task<IResult> StudentDetails(int id, HttpContext context, IAntiforgery csrf, SurveyDb db, RegistrationService service)
    {
        var employee = EmployeeAccess.Id(context.User);
        var student = await db.Participants.AsNoTracking().Include(row => row.Response).SingleOrDefaultAsync(row => row.Id == id &&
            (employee == null || row.EmployeeId == employee));
        if (student is null) return Results.NotFound();
        var isAdmin = context.User.IsInRole("Admin");
        var report = isAdmin ? (await service.ReportAsync(id)).SingleOrDefault() : null;
        var invitationSms = new SmsDiagnostics(student.Delivery, student.InvitationSmsDeliveryStatus, student.InvitationSmsGatewayId,
            student.InvitationSmsAttemptedAt, student.InvitationSmsCheckedAt, student.InvitationSmsHttpStatus, student.InvitationSmsGatewayMessage);
        var response = student.Response;
        var completionSms = response is null ? null : new SmsDiagnostics(response.CompletionSmsStatus, response.CompletionSmsDeliveryStatus,
            response.CompletionSmsGatewayId, response.CompletionSmsAttemptedAt, response.CompletionSmsCheckedAt,
            response.CompletionSmsHttpStatus, response.CompletionSmsGatewayMessage);
        var copyButton = "";
        if (isAdmin)
        {
            var text = $"شناسهٔ ثبت: {id}\n{SmsReport("پیامک دعوت", invitationSms)}\n\n{SmsReport("پیامک تکمیل", completionSms)}";
            copyButton = $"<button type='button' class='sms-copy-button' data-sms-copy='{E(text)}' " +
                "aria-label='کپی گزارش فنی پیامک‌ها' title='کپی گزارش فنی پیامک‌ها' data-icon='clipboard'></button>";
        }

        var body = $"""
            <section>
                <p>موبایل <b dir="ltr">{E(student.Phone)}</b></p>
                <div class="student-sms">
                    <div>
                        <div>پیامک دعوت: {E(SmsStatus(invitationSms))}</div>
                        <div>پیامک تکمیل: {E(SmsStatus(completionSms))}</div>
                    </div>
                    {copyButton}
                </div>
                <p data-sms-copy-notice role="status"></p>
            """;
        if (report is not null)
        {
            var questions = await Questionnaires.ForInvitation(db, student.QuestionnaireId);
            body += $"<p>سال تولد {report.BirthYear} · {E(report.FieldOfStudy)} · {E(report.EducationLevel)} · {E(report.Job)}</p><ol>" +
                string.Concat(questions.Select((question, index) =>
                    $"<li><strong>{E(question.Title)}</strong> — {E(question.Options.FirstOrDefault(option => option.Code == report.Choices.ElementAtOrDefault(index))?.Label)}</li>")) + "</ol>";
        }
        else body += response is not null ? "<p>پرسشنامه تکمیل شده است.</p>" : "<p>هنوز پاسخی ثبت نشده است.</p>";
        return Panel(context, csrf, student.FullName, body + "</section>");
    }

    private static async Task<IResult> Register(HttpContext context, IAntiforgery csrf, RegistrationService service)
    {
        var form = await context.Request.ReadFormAsync();
        var input = new RegisterInput(form["firstName"], form["lastName"], form["phone"]);
        var (status, result) = await service.RegisterAsync(input, EmployeeAccess.Id(context.User));
        var accepted = result?.Delivery == "پذیرفته‌شده توسط پنل";
        var message = status switch
        {
            400 => "نام، نام خانوادگی و شماره موبایل معتبر وارد کنید.",
            409 => "این شماره قبلاً ثبت شده است.",
            _ when accepted => "دانشجو ثبت شد و پنل پیامک دعوت را پذیرفت.",
            _ when result?.Preview is not null => "دانشجو ثبت شد. لینک دعوت آزمایشی آماده است.",
            _ => $"دانشجو ثبت شد. وضعیت پیامک: {result?.Delivery}"
        };
        if (context.Request.Headers.Accept.Any(value => value?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true))
            return Results.Json(new { message, preview = result?.Preview }, statusCode: status);
        return RegistrationPage(context, csrf, message, result is null ? input : null, result?.Preview, status);
    }

    private static async Task<IResult> Retry(int id, RegistrationService service, HttpContext context)
    {
        var result = await service.RetryAsync(id, EmployeeAccess.Id(context.User));
        return result is null
            ? Page("دعوت قابل صدور نیست", "<a href='/participants'>بازگشت</a>", 409)
            : InvitePage(result);
    }

    private static IResult InvitePage(InvitationResult result) => result.Preview is { } preview
        ? Page("دعوت آزمایشی", $"<p><a href='{E(preview)}'>باز کردن فرم آزمایشی</a></p><a href='/participants'>فهرست شرکت‌کنندگان</a>")
        : Results.Redirect("/participants");

    private static async Task<IResult> Open(string token, HttpContext context, IAntiforgery csrf, RegistrationService service, SurveyDb db)
    {
        var state = await service.InvitationAsync(token);
        if (SurveyState(state) is { } finished) return finished;
        return SurveyForm(csrf, context, token, state!.FullName, await Questionnaires.ForInvitation(db, state.QuestionnaireId));
    }

    private static async Task<IResult> Complete(string token, HttpContext context, IAntiforgery csrf, RegistrationService service, SurveyDb db)
    {
        var state = await service.InvitationAsync(token);
        if (SurveyState(state) is { } finished) return finished;
        var questions = await Questionnaires.ForInvitation(db, state!.QuestionnaireId);
        var form = await context.Request.ReadFormAsync();
        _ = int.TryParse(RegistrationService.Digits(form["year"].ToString().Trim()), out var birthYear);
        var input = new CompleteInput(birthYear, form["major"], form["degree"], form["job"], null, null, null, null, null, null);
        var choices = questions.Select((_, index) => (string?)form[$"q{index}"]).ToArray();
        var result = await service.CompleteAsync(token, input, choices);
        return result == Submission.Invalid
            ? SurveyForm(csrf, context, token, state.FullName, questions, form)
            : Results.Redirect($"/survey/{Uri.EscapeDataString(token)}");
    }

    private static IResult RegistrationPage(HttpContext context, IAntiforgery csrf, string? message = null, RegisterInput? input = null, string? preview = null, int status = 200)
    {
        var notice = $"<div class='registration-notice' data-registration-notice role='{(status >= 400 ? "alert" : "status")}' data-tone='{(status >= 400 ? "error" : "success")}' {(message is null ? "hidden" : "")}>{E(message)}" +
            (preview is null ? "" : $" <a href='{E(preview)}'>باز کردن فرم آزمایشی</a>") + "</div>";
        var form = Form(csrf, context, "/participants", "<div class='field-pair'>" +
            Field("firstName", "نام", value: input?.FirstName, maxLength: 100, autofocus: true, icon: "account") +
            Field("lastName", "نام خانوادگی", value: input?.LastName, maxLength: 100, icon: "account") + "</div>" +
            Field("phone", "شماره موبایل", "tel", input?.PhoneNumber, icon: "phone"), "ثبت و ارسال دعوت");
        return Panel(context, csrf, "افزودن دانشجو", $"<div class='registration-card' data-registration>{notice}{form}</div>", status == 201 ? 200 : status);
    }

    internal static string Status(ParticipantSummary row) => row.Completed ? "completed" : row.Expires <= DateTime.UtcNow ? "expired" : "pending";

    internal static string Filters(string path, string? search, string current, (string Value, string Label)[] options, string extra = "") =>
        $"<form class='filters' method='get' action='{path}'>{extra}<label>جست‌وجو<input name='q' value='{E(search)}'></label>" +
        "<label>وضعیت<select name='status'><option value=''>همه</option>" +
        string.Concat(options.Select(option => $"<option value='{option.Value}' {(current == option.Value ? "selected" : "")}>{option.Label}</option>")) +
        "</select></label><button>اعمال فیلتر</button></form>";
}




