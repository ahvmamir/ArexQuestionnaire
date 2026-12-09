using ClosedXML.Excel;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static WebPages;

internal sealed record ReportTable(string Title, string[] Headings, IReadOnlyList<string[]> Rows);

internal static partial class AdminRoutes
{
    private static readonly SemaphoreSlim PdfSlots = new(2);

    private static IResult Reports(HttpContext context, IAntiforgery csrf)
    {
        (string Label, string Url)[] reports =
            [("وضعیت دانشجوها", "/report/students"), ("عملکرد کارمندان", "/report/employees"), ("پاسخ پرسش‌ها", "/report/answers")];
        var rows = string.Concat(reports.Select(report =>
            $"<tr{RowAction(report.Url, report.Label)}><td>{E(report.Label)}</td><td class='row-indicator' aria-hidden='true'>‹</td></tr>"));
        return Panel(context, csrf, "گزارش", $"<div class='table'><table><thead><tr><th>گزارش</th><th aria-label='عملیات'></th></tr></thead><tbody>{rows}</tbody></table></div>");
    }

    private static async Task<IResult> Report(string kind, HttpContext context, IAntiforgery csrf, SurveyDb db,
        RegistrationService service, IConfiguration configuration, ILogger<ReportTable> logger)
    {
        var query = context.Request.Query;
        var filter = query["status"].ToString();
        int? employee = int.TryParse(query["employee"], out var employeeId) ? employeeId : null;
        int? question = int.TryParse(query["question"], out var questionIndex) && questionIndex >= 0 ? questionIndex : null;
        if (kind is not ("students" or "employees" or "answers")) return Results.NotFound();
        var versions = kind == "answers"
            ? await db.Questionnaires.AsNoTracking().Where(row => row.Published).OrderByDescending(row => row.Id).ToListAsync()
            : [];
        var version = int.TryParse(query["version"], out var chosen) ? chosen : versions.FirstOrDefault()?.Id ?? 0;
        var snapshot = versions.Find(row => row.Id == version);
        if (kind == "answers" && version != 0 && snapshot is null) return Results.NotFound();

        var students = kind is "students" or "employees" ? await service.ListAsync(employee) : [];
        var report = kind switch
        {
            "students" => new ReportTable("وضعیت دانشجوها", ["نام و نام خانوادگی", "موبایل", "وضعیت پاسخ", "وضعیت پیامک"],
                students.Where(row => filter.Length == 0 || filter == WebRoutes.Status(row)).Select(row => new[]
                {
                    row.FullName, row.Phone, WebRoutes.Status(row) switch {
                        "completed" => "پاسخ داده‌شده", "expired" => "منقضی", _ => "در انتظار پاسخ"
                    }, row.Delivery
                }).ToArray()),
            "employees" => await EmployeeReport(db, employee, students),
            _ => await AnswerReport(service, snapshot, question)
        };
        var export = query["format"].ToString();
        if (export == "xlsx")
        {
            using var book = new XLWorkbook();
            var sheet = book.Worksheets.Add("گزارش");
            sheet.RightToLeft = true;
            for (var col = 0; col < report.Headings.Length; col++)
            {
                sheet.Cell(1, col + 1).Value = report.Headings[col];
                sheet.Column(col + 1).Width = 28;
            }
            sheet.Row(1).Style.Font.Bold = true;
            for (var row = 0; row < report.Rows.Count; row++)
                for (var col = 0; col < report.Rows[row].Length; col++)
                    sheet.Cell(row + 2, col + 1).Value = report.Rows[row][col];
            using var stream = new MemoryStream();
            book.SaveAs(stream);
            return Results.File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{kind}.xlsx");
        }
        var table = Table(report.Headings, report.Rows);
        if (export == "pdf")
        {
            if (!await PdfSlots.WaitAsync(TimeSpan.FromSeconds(5), context.RequestAborted))
                return Error(context, csrf, "سرویس PDF مشغول است. دوباره تلاش کنید.", "/report", 503);
            try
            {
                using var playwright = await Playwright.CreateAsync();
                await using var browser = await playwright.Chromium.LaunchAsync(new()
                {
                    Headless = true,
                    ExecutablePath = configuration["Pdf:ChromePath"],
                    Timeout = 15000
                });
                var page = await browser.NewPageAsync();
                await page.SetContentAsync($"<!doctype html><html dir='rtl' lang='fa'><meta charset='utf-8'><style>body{{font:12pt 'Noto Sans Arabic',Tahoma,sans-serif}} table{{width:100%;border-collapse:collapse}} th,td{{border:1px solid #9aafbd;padding:7px;text-align:right}} thead{{display:table-header-group}} tr{{break-inside:avoid}}</style><h1>{E(report.Title)}</h1>{table}</html>");
                var pdf = await page.PdfAsync(new() { Format = "A4", Margin = new() { Top = "14mm", Bottom = "14mm", Left = "12mm", Right = "12mm" } });
                return Results.File(pdf, "application/pdf", $"{kind}.pdf");
            }
            catch (PlaywrightException error)
            {
                logger.LogWarning("PDF rendering failed ({ErrorType}).", error.GetType().Name);
                return Error(context, csrf, "تولید PDF در دسترس نیست.", "/report", 503);
            }
            finally { PdfSlots.Release(); }
        }
        var route = "/report/" + kind;
        var arguments = $"{route}?version={version}&employee={employee}&question={question}&status={Uri.EscapeDataString(filter)}";
        var controls = kind == "answers" ?
            $"<form class='filters' action='{route}'><label>نسخه<select name='version'><option value='0'>نسخهٔ اولیه</option>" +
            string.Concat(versions.Select(row => $"<option value='{row.Id}' {(version == row.Id ? "selected" : "")}>نسخه {row.Id}</option>")) +
            "</select></label><button>نمایش نسخه</button></form>" : "";
        controls += $"<div class='actions'><a class='button' href='{E(arguments + "&format=xlsx")}'>خروجی Excel</a>" +
            $"<a class='button' href='{E(arguments + "&format=pdf")}'>خروجی PDF</a></div>";
        return Panel(context, csrf, report.Title, controls + table);
    }

    private static async Task<ReportTable> EmployeeReport(SurveyDb db, int? id, List<ParticipantSummary> students)
    {
        var employees = await db.Employees.AsNoTracking().Where(row => id == null || row.Id == id).OrderBy(row => row.LastName).ToListAsync();
        return new("عملکرد کارمندان", ["کارمند", "تعداد ثبت", "تکمیل‌شده", "بدون پاسخ"],
            employees.Select(employee =>
            {
                var own = students.Where(row => row.EmployeeId == employee.Id).ToArray();
                var complete = own.Count(row => row.Completed);
                return new[] { $"{employee.FirstName} {employee.LastName}", own.Length.ToString(), complete.ToString(),
                    (own.Length - complete).ToString() };
            }).ToArray());
    }

    private static async Task<ReportTable> AnswerReport(RegistrationService service, Questionnaire? snapshot, int? selection)
    {
        var items = Questionnaires.Read(snapshot);
        var all = (await service.ReportAsync()).Where(row => row.QuestionnaireId == snapshot?.Id).ToArray();
        var rows = new List<string[]>();
        for (var index = 0; index < items.Length; index++)
        {
            if (selection is not null && selection != index) continue;
            var question = items[index];
            var tally = all.Where(row => row.Choices.Length > index).ToLookup(row => row.Choices[index]);
            var total = tally.Sum(group => group.Count());
            foreach (var option in question.Options)
            {
                var count = tally[option.Code].Count();
                rows.Add([question.Title, option.Label, count.ToString(), (total == 0 ? 0 : count * 100d / total).ToString("0.#") + "٪"]);
            }
        }
        return new("پاسخ پرسش‌ها", ["پرسش", "گزینه", "تعداد", "درصد"], rows);
    }

    private static string Table(string[] headers, IReadOnlyList<string[]> rows)
    {
        var head = string.Concat(headers.Select(header => $"<th scope='col'>{E(header)}</th>"));
        var body = rows.Count == 0 ? $"<tr><td colspan='{headers.Length}'>داده‌ای برای نمایش نیست.</td></tr>" :
            string.Concat(rows.Select(row => "<tr>" + string.Concat(row.Select(cell => $"<td>{(E(cell))}</td>")) + "</tr>"));
        return $"<div class='table'><table><thead><tr>{head}</tr></thead><tbody>{body}</tbody></table></div>";
    }
}

