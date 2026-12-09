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

    private static async Task<IResult> List(HttpContext context, IAntiforgery csrf, RegistrationService service, SurveyDb db)
    {
        var query = context.Request.Query;
        var search = RegistrationService.Digits(query["q"].ToString().Trim());
        var filter = query["status"].ToString();
        int? employee = context.User.IsInRole("Admin") && int.TryParse(query["employee"], out var id) ? id : EmployeeAccess.Id(context.User);
        var records = (await service.ListAsync(employee)).Where(row =>
            (search.Length == 0 || row.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) || row.Phone.Contains(search)) &&
            (filter.Length == 0 || filter == Status(row))).ToArray();
        var isAdmin = context.User.IsInRole("Admin");
        var employeeOptions = await db.Employees.AsNoTracking().Where(row => isAdmin || row.Id == employee)
            .Select(row => new { row.Id, row.FirstName, row.LastName }).OrderBy(row => row.LastName).ToListAsync();
        var employeeNames = employeeOptions.ToDictionary(row => row.Id, row => row.FirstName + " " + row.LastName);
        var employeeFilter = isAdmin ? "<label>ثبت‌کننده<select name='employee'><option value=''>همه</option>" +
            string.Concat(employeeOptions.Select(row => $"<option value='{row.Id}' {(employee == row.Id ? "selected" : "")}>{E(row.FirstName + " " + row.LastName)}</option>")) + "</select></label>" : "";
        var rows = string.Concat(records.Select(person =>
        {
            var retry = person.CanRetry
                ? Form(csrf, context, $"/participants/{person.Id}/invite", "", "صدور دعوت تازه")
                : "";
            var state = person.Completed ? "تکمیل شده" : person.Expires <= DateTime.UtcNow ? "منقضی" : "در انتظار پاسخ";
            var rowAction = RowAction($"/participants/{person.Id}", $"جزئیات {person.FullName}");
            var registrar = person.EmployeeId is { } employeeId && employeeNames.TryGetValue(employeeId, out var employeeName)
                ? employeeName : "بدون کارمند ثبت‌کننده";
            return $"<tr{rowAction}><td>{E(person.FullName)}</td><td class='phone-cell'><bdi dir='ltr'>{E(person.Phone)}</bdi></td><td>{E(registrar)}</td><td><span class='status' data-state='{Status(person)}'>{state}</span></td><td>{E(person.Delivery)}{retry}</td></tr>";
        }));

        if (rows.Length == 0) rows = "<tr><td class='empty' colspan='5'>دانشجویی برای نمایش پیدا نشد.</td></tr>";
        var table = $"<div class='table'><table><thead><tr><th>نام</th><th>موبایل</th><th>کارمند ثبت‌کننده</th><th>پرسشنامه</th><th>پیامک</th></tr></thead><tbody>{rows}</tbody></table></div>";
        return Panel(context, csrf, context.User.IsInRole("Admin") ? "دانشجوها" : "سوابق ثبت",
            Filters("/participants", query["q"], filter, [("completed", "پاسخ داده‌شده"), ("pending", "در انتظار پاسخ"), ("expired", "منقضی")],
                employeeFilter) +
            $"<p>{records.Length} دانشجو</p>" + table);
    }

    private static async Task<IResult> StudentDetails(int id, HttpContext context, IAntiforgery csrf, SurveyDb db, RegistrationService service)
    {
        var employee = EmployeeAccess.Id(context.User);
        var student = await db.Participants.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id &&
            (employee == null || row.EmployeeId == employee));
        if (student is null) return Results.NotFound();
        var completed = await db.SurveyResponses.AnyAsync(row => row.ParticipantId == id);
        var report = context.User.IsInRole("Admin") ? (await service.ReportAsync(id)).SingleOrDefault() : null;
        var body = $"<section><p>موبایل <b dir='ltr'>{E(student.Phone)}</b></p><p>وضعیت پیامک: {E(student.Delivery)}</p>";
        if (report is not null)
        {
            var questions = await Questionnaires.ForInvitation(db, student.QuestionnaireId);
            body += $"<p>سال تولد {report.BirthYear} · {E(report.FieldOfStudy)} · {E(report.EducationLevel)} · {E(report.Job)}</p><ol>" +
                string.Concat(questions.Select((question, index) =>
                    $"<li><strong>{E(question.Title)}</strong> — {E(question.Options.FirstOrDefault(option => option.Code == report.Choices.ElementAtOrDefault(index))?.Label)}</li>")) + "</ol>";
        }
        else body += completed ? "<p>پرسشنامه تکمیل شده است.</p>" : "<p>هنوز پاسخی ثبت نشده است.</p>";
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
        return SurveyState(state) ?? SurveyForm(csrf, context, token, await Questionnaires.ForInvitation(db, state!.QuestionnaireId));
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
            ? SurveyForm(csrf, context, token, questions, form)
            : Results.Redirect($"/survey/{Uri.EscapeDataString(token)}");
    }

    private static IResult RegistrationPage(HttpContext context, IAntiforgery csrf, string? message = null, RegisterInput? input = null, string? preview = null, int status = 200)
    {
        var notice = $"<div class='registration-notice' data-registration-notice role='{(status >= 400 ? "alert" : "status")}' data-tone='{(status >= 400 ? "error" : "success")}' {(message is null ? "hidden" : "")}>{E(message)}" +
            (preview is null ? "" : $" <a href='{E(preview)}'>باز کردن فرم آزمایشی</a>") + "</div>";
        var form = Form(csrf, context, "/participants", Field("firstName", "نام", value: input?.FirstName, maxLength: 100) +
            Field("lastName", "نام خانوادگی", value: input?.LastName, maxLength: 100) +
            Field("phone", "شماره موبایل", "tel", input?.PhoneNumber), "ثبت و ارسال دعوت");
        return Panel(context, csrf, "ثبت دانشجو", $"<div data-registration>{notice}{form}</div>", status == 201 ? 200 : status);
    }

    internal static string Status(ParticipantSummary row) => row.Completed ? "completed" : row.Expires <= DateTime.UtcNow ? "expired" : "pending";

    internal static string Filters(string path, string? search, string current, (string Value, string Label)[] options, string extra = "") =>
        $"<form class='filters' method='get' action='{path}'>{extra}<label>جست‌وجو<input name='q' value='{E(search)}'></label>" +
        "<label>وضعیت<select name='status'><option value=''>همه</option>" +
        string.Concat(options.Select(option => $"<option value='{option.Value}' {(current == option.Value ? "selected" : "")}>{option.Label}</option>")) +
        "</select></label><button>اعمال فیلتر</button></form>";
}




