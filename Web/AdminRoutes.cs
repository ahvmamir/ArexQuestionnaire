using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using static WebPages;

internal static partial class AdminRoutes
{
    internal static void Map(WebApplication app)
    {
        app.MapGet("/dashboard", Dashboard).RequireAuthorization("Admin");
        app.MapGet("/employees", Employees).RequireAuthorization("Admin");
        app.MapPost("/employees", CreateEmployee).RequireAuthorization("Admin");
        app.MapPost("/employees/{id:int}/{action}", UpdateEmployee).RequireAuthorization("Admin");
        app.MapGet("/questions", Questions).RequireAuthorization("Admin");
        app.MapPost("/questions/save", SaveQuestion).RequireAuthorization("Admin");
        app.MapGet("/questions/history", QuestionHistory).RequireAuthorization("Admin");
        app.MapPost("/questions/change-order", ChangeOrder).RequireAuthorization("Admin");
        app.MapPost("/questions/publish", Publish).RequireAuthorization("Admin");
        app.MapGet("/report", Reports).RequireAuthorization("Admin");
        app.MapGet("/report/{kind}", Report).RequireAuthorization("Admin");
    }

    private static async Task<IResult> Dashboard(HttpContext context, IAntiforgery csrf, SurveyDb db, RegistrationService service)
    {
        var students = await service.ListAsync();
        var groups = new[] { ("completed", "پاسخ داده‌شده", "#277e71"), ("pending", "در انتظار پاسخ", "#377bac"), ("expired", "منقضی", "#a36323") };
        var counts = groups.Select(group => students.Count(row => WebRoutes.Status(row) == group.Item1)).ToArray();
        var studentCards = Card("/participants", "کل دانشجوها", students.Count) + string.Concat(groups.Select((group, index) =>
            Card("/participants?status=" + group.Item1, group.Item2, counts[index])));
        double offset = 0;
        var segments = new List<string>();
        for (var index = 0; index < groups.Length; index++)
        {
            if (counts[index] == 0) continue;
            var size = 100d * counts[index] / students.Count;
            var first = (offset * 3.6 - 90) * Math.PI / 180;
            var last = ((offset + size) * 3.6 - 90) * Math.PI / 180;
            var shape = size >= 100 ? "<circle cx='50' cy='50' r='49'/>" :
                FormattableString.Invariant($"<path d='M 50 50 L {50 + 49 * Math.Cos(first):0.######} {50 + 49 * Math.Sin(first):0.######} A 49 49 0 {(size > 50 ? 1 : 0)} 1 {50 + 49 * Math.Cos(last):0.######} {50 + 49 * Math.Sin(last):0.######} Z'/>");
            segments.Add($"<a href='/participants?status={groups[index].Item1}' aria-label='{groups[index].Item2}، {counts[index]}' fill='{groups[index].Item3}'>{shape}</a>");
            offset += size;
        }
        var chart = $"<svg class='pie' viewBox='0 0 100 100' aria-label='نمودار وضعیت دانشجوها'><circle cx='50' cy='50' r='49' fill='#e1eaf2'/>{string.Concat(segments)}</svg>";
        var legend = string.Concat(groups.Select((group, index) =>
            $"<li><a href='/participants?status={group.Item1}'><span class='swatch' style='background:{group.Item3}'></span>{group.Item2} · {counts[index]}</a></li>"));
        var employees = await db.Employees.AsNoTracking().OrderBy(row => row.LastName).ToListAsync();
        var employeeCards = Card("/employees", "کل کارمندان", employees.Count) + string.Concat(employees.Select(row =>
            Card($"/participants?employee={row.Id}", row.FirstName + " " + row.LastName, students.Count(student => student.EmployeeId == row.Id))));
        var active = await Questionnaires.Active(db);
        var responses = (await service.ReportAsync()).Where(row => row.QuestionnaireId == active?.Id).ToArray();
        var questionCards = string.Concat(Questionnaires.Read(active).Select((question, index) =>
            Card($"/report/answers?version={active?.Id ?? 0}&question={index}", question.Title, responses.Count(row => row.Choices.Length > index))));
        return Panel(context, csrf, "داشبورد", $"<section><h2>وضعیت دانشجوها</h2><div class='grid'>{studentCards}</div>" +
            $"<div class='pie-layout'>{chart}<ul>{legend}</ul></div></section>" +
            $"<section><h2>ثبت‌های کارمندان</h2><div class='grid'>{employeeCards}</div></section>" +
            $"<section><h2>پاسخ‌های پرسشنامهٔ فعال</h2><div class='grid'>{questionCards}</div></section>");
    }

    private static string Card(string href, string label, int value) =>
        $"<a class='card' href='{E(href)}'>{E(label)}<strong>{value}</strong></a>";

    private static async Task<IResult> Employees(HttpContext context, IAntiforgery csrf, SurveyDb db, RegistrationService service)
    {
        var query = context.Request.Query;
        var search = RegistrationService.Digits(query["q"].ToString().Trim());
        var filter = query["status"].ToString();
        var employees = await db.Employees.AsNoTracking().OrderBy(row => row.LastName).ToListAsync();
        var students = await service.ListAsync();
        var rows = string.Concat(employees.Where(row =>
            (filter.Length == 0 || filter == (row.Enabled ? "enabled" : "disabled")) &&
            (search.Length == 0 || (row.FirstName + " " + row.LastName).Contains(search, StringComparison.OrdinalIgnoreCase) ||
                row.NationalId.Contains(search) || row.Phone.Contains(search))).Select(row =>
        {
            var count = students.Count(student => student.EmployeeId == row.Id);
            var actions = Form(csrf, context, $"/employees/{row.Id}/toggle", "", row.Enabled ? "غیرفعال‌سازی" : "فعال‌سازی") +
                Form(csrf, context, $"/employees/{row.Id}/reset", "", "ریست رمز") +
                $"<a class='button secondary' data-icon='report' href='/report/employees?employee={row.Id}'>آمار کارمند</a>";
            return $"<tr{RowAction($"/report/employees?employee={row.Id}", $"آمار کارمند {row.FirstName} {row.LastName}")}><td>{E(row.FirstName)}</td><td>{E(row.LastName)}</td><td dir='ltr'>{E(row.NationalId)}</td><td dir='ltr'>{E(row.Phone)}</td>" +
                $"<td><span class='status' data-state='{(row.Enabled ? "enabled" : "disabled")}'>{(row.Enabled ? "فعال" : "غیرفعال")}</span></td><td>{count}</td><td><div class='actions'>{actions}</div></td></tr>";
        }));
        var create = Form(csrf, context, "/employees", Field("first", "نام", maxLength: 100) + Field("last", "نام خانوادگی", maxLength: 100) +
            Field("nationalId", "کد ملی", "tel", maxLength: 10) + Field("phone", "موبایل", "tel", maxLength: 11), "ساخت حساب");
        if (rows.Length == 0) rows = "<tr><td class='empty' colspan='7'>کارمندی برای نمایش پیدا نشد.</td></tr>";
        return Panel(context, csrf, "کارمندان", "<button type='button' data-dialog='employee-new'>کارمند جدید</button>" +
            $"<dialog id='employee-new' aria-labelledby='employee-title'><h2 id='employee-title'>کارمند جدید</h2>{create}<button type='button' class='secondary' data-close>انصراف</button></dialog>" +
            WebRoutes.Filters("/employees", query["q"], filter, [("enabled", "فعال"), ("disabled", "غیرفعال")]) +
            $"<div class='table'><table><thead><tr><th>نام</th><th>نام خانوادگی</th><th>کد ملی</th><th>موبایل</th><th>وضعیت</th><th>ثبت‌ها</th><th>عملیات</th></tr></thead><tbody>{rows}</tbody></table></div>");
    }

    private static async Task<IResult> CreateEmployee(HttpContext context, IAntiforgery csrf, SurveyDb db, IConfiguration config)
    {
        var data = await context.Request.ReadFormAsync();
        var employee = new Employee
        {
            FirstName = data["first"].ToString().Trim(),
            LastName = data["last"].ToString().Trim(),
            NationalId = RegistrationService.Digits(data["nationalId"].ToString().Trim()),
            Phone = RegistrationService.Digits(data["phone"].ToString().Trim())
        };
        if (employee.FirstName.Length is 0 or > 100 || employee.LastName.Length is 0 or > 100 ||
            !Regex.IsMatch(employee.NationalId, "^[0-9]{10}$") || !Regex.IsMatch(employee.Phone, "^09[0-9]{9}$") ||
            employee.NationalId == config["Accounts:Admin:Username"])
            return Error(context, csrf, "اطلاعات کارمند نامعتبر است.", "/employees", 400);
        employee.PasswordHash = EmployeeAccess.Passwords.HashPassword(employee, employee.NationalId);
        db.Employees.Add(employee);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException error) when (error.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 2067 })
        { return Error(context, csrf, "این کد ملی ثبت شده است.", "/employees", 409); }
        return Results.Redirect("/employees");
    }

    private static async Task<IResult> UpdateEmployee(int id, string action, SurveyDb db)
    {
        var employee = await db.Employees.FindAsync(id);
        if (employee is null || action is not ("toggle" or "reset")) return Results.NotFound();
        var version = Guid.NewGuid().ToString("N");
        if (action == "toggle")
            await db.Employees.Where(row => row.Id == id && row.SessionVersion == employee.SessionVersion)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Enabled, !employee.Enabled).SetProperty(row => row.SessionVersion, version));
        else
        {
            var hash = EmployeeAccess.Passwords.HashPassword(employee, employee.NationalId);
            await db.Employees.Where(row => row.Id == id && row.SessionVersion == employee.SessionVersion)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.PasswordHash, hash)
                    .SetProperty(row => row.MustChange, true).SetProperty(row => row.SessionVersion, version));
        }
        return Results.Redirect("/employees");
    }

    private static async Task<IResult> Questions(HttpContext context, IAntiforgery csrf, SurveyDb db, RegistrationService service)
    {
        var active = await Questionnaires.Active(db);
        var draft = await db.Questionnaires.AsNoTracking().SingleOrDefaultAsync(row => !row.Published);
        var items = Questionnaires.Read(draft ?? active);
        var original = Questionnaires.Read(active);
        var reports = (await service.ReportAsync()).Where(row => row.QuestionnaireId == active?.Id).ToArray();
        var rows = string.Concat(items.Select((item, index) =>
        {
            var publishedIndex = Array.FindIndex(original, question => item.Title == question.Title && item.Options.SequenceEqual(question.Options));
            var stats = publishedIndex >= 0 ? reports.Count(row => row.Choices.Length > publishedIndex).ToString() : "۰";
            var rowAction = publishedIndex >= 0 ? RowAction($"/report/answers?version={active?.Id ?? 0}&question={publishedIndex}", $"آمار {item.Title}") : "";
            var edit = QuestionDialog(context, csrf, draft, active, index, item);
            return $"<tr data-position='{index}'{rowAction}><td><span class='drag-grip' data-grip title='برای جابه‌جایی بکشید' aria-hidden='true'>⠿</span> {index + 1}</td><td>{E(item.Title)}</td><td>{item.Options.Length}</td><td>{stats}</td><td><div class='row-actions'>{edit}{OrderActions(index, items.Length)}</div></td></tr>";
        }));
        var publish = draft is null ? "" : Form(csrf, context, "/questions/publish",
            $"<input type='hidden' name='draft' value='{draft.Id}'><input type='hidden' name='revision' value='{Revision(draft, active)}'>", "انتشار پرسشنامه");
        return Panel(context, csrf, "پرسش‌ها", $"<p>{(draft is null ? "نسخهٔ فعال" : "پیش‌نویس در حال ویرایش")}</p>" +
            $"<div class='page-tools'>{QuestionDialog(context, csrf, draft, active, -1, null)}{publish}<a class='button secondary' data-icon='history' href='/questions/history'>تاریخچهٔ نسخه‌ها</a></div>" +
            OrderForm(context, csrf, draft, active) +
            $"<div class='table'><table data-order-questions><thead><tr><th>ردیف</th><th>پرسش</th><th>گزینه‌ها</th><th>پاسخ‌ها</th><th>عملیات</th></tr></thead><tbody>{rows}</tbody></table></div>");
    }

    private static string QuestionDialog(HttpContext context, IAntiforgery csrf, Questionnaire? draft, Questionnaire? active, int index, Question? item)
    {
        var operation = index < 0 ? "افزودن سؤال" : "ویرایش سؤال";
        var id = index < 0 ? "new-question" : $"question-{index}";
        var answers = E(item is null ? "" : string.Join("\n", item.Options.Select(option => option.Label)));
        var form = Form(csrf, context, "/questions/save", $"<input type='hidden' name='index' value='{index}'>" +
            $"<input type='hidden' name='draft' value='{draft?.Id ?? 0}'><input type='hidden' name='revision' value='{Revision(draft, active)}'>" +
            Field("title", "متن سؤال", value: item?.Title, maxLength: 350) +
            $"<label>هر گزینه در یک خط<textarea name='options' rows='6' required maxlength='2000'>{answers}</textarea></label>", "ذخیره پیش‌نویس");
        return $"<button type='button' data-dialog='{id}'>{operation}</button><dialog id='{id}' aria-label='{operation}'><h2>{operation}</h2>{form}<button type='button' class='secondary' data-close>انصراف</button></dialog>";
    }

    private static async Task<IResult> SaveQuestion(HttpContext context, IAntiforgery csrf, SurveyDb db)
    {
        var data = await context.Request.ReadFormAsync();
        var title = data["title"].ToString().Trim();
        var options = data["options"].ToString().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (!int.TryParse(data["index"], out var index) || index < -1 || title.Length is 0 or > 350 ||
            options.Length is < 2 or > 12 || options.Any(option => option.Length > 150) || options.Distinct().Count() != options.Length)
            return Error(context, csrf, "متن سؤال و بین ۲ تا ۱۲ گزینهٔ متفاوت وارد کنید.", "/questions", 400);
        var (draft, source) = await ReadDraft(db, data);
        if (source is null) return Stale(context, csrf);
        if (index >= source.Count || (index == -1 && source.Count >= 30))
            return Error(context, csrf, "تعداد سؤال‌ها یا شماره سؤال معتبر نیست.", "/questions", 400);
        var previous = index < 0 ? null : source[index];
        var question = new Question(title, options.Select(label =>
            previous?.Options.FirstOrDefault(option => option.Label == label) ??
                new QuestionOption(Guid.NewGuid().ToString("N"), label)).ToArray());
        if (index == -1) source.Add(question);
        else source[index] = question;
        return await StoreDraft(context, csrf, db, draft, source);
    }

    private static async Task<IResult> StoreDraft(HttpContext context, IAntiforgery csrf, SurveyDb db, Questionnaire? draft, List<Question> source)
    {
        var content = Questionnaires.Write(source.ToArray());
        if (draft is not null)
        {
            if (await db.Questionnaires.Where(row => row.Id == draft.Id && !row.Published && row.Content == draft.Content)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Content, content)) == 1) return Results.Redirect("/questions");
            return Error(context, csrf, "پیش‌نویس تغییر کرده است.", "/questions", 409);
        }
        db.Questionnaires.Add(new Questionnaire { Content = content });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException error) when (error.InnerException is Microsoft.Data.Sqlite.SqliteException { SqliteExtendedErrorCode: 2067 })
        { return Error(context, csrf, "پیش‌نویس دیگری ایجاد شده است.", "/questions", 409); }
        return Results.Redirect("/questions");
    }

    private static string Revision(Questionnaire? draft, Questionnaire? active) => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes((draft ?? active)?.Content ?? "")));

    private static async Task<IResult> Publish(HttpContext context, IAntiforgery csrf, SurveyDb db)
    {
        var form = await context.Request.ReadFormAsync();
        if (!int.TryParse(form["draft"], out var id)) return Results.BadRequest();
        var row = await db.Questionnaires.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id && !item.Published);
        if (row is null || Revision(row, null) != form["revision"] ||
            await db.Questionnaires.Where(item => item.Id == id && !item.Published && item.Content == row.Content)
                .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Published, true)) != 1)
            return Error(context, csrf, "پیش‌نویس تغییر کرده است.", "/questions", 409);
        return Results.Redirect("/questions");
    }

    private static IResult Error(HttpContext context, IAntiforgery csrf, string message, string back, int status) =>
        Panel(context, csrf, "عملیات انجام نشد", $"<p role='alert'>{E(message)}</p><a href='{back}'>بازگشت</a>", status);
}








