using ClosedXML.Excel;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using static WebPages;

internal sealed record ReportTable(string Title, string[] Headings, IReadOnlyList<string[]> Rows);

internal static partial class AdminRoutes
{
    private static readonly SemaphoreSlim PdfSlots = new(2);

    private static async Task<IResult> Report(HttpContext context, IAntiforgery csrf, SurveyDb db,
        IConfiguration configuration, ILogger<ReportTable> logger)
    {
        var report = await ParticipantReportTable(db);
        var query = context.Request.Query;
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
            sheet.SheetView.FreezeRows(1);
            for (var row = 0; row < report.Rows.Count; row++)
                for (var col = 0; col < report.Rows[row].Length; col++)
                    sheet.Cell(row + 2, col + 1).Value = report.Rows[row][col];
            using var stream = new MemoryStream();
            book.SaveAs(stream);
            return Results.File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "participants.xlsx");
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
                var pdfTables = report.Rows.Count == 0 ? table : string.Concat(report.Rows.Select(row =>
                    Table(["مشخصات و پرسش‌ها", "مقدار و پاسخ"], report.Headings.Zip(row, (heading, value) => new[] { heading, value }).ToArray())));
                await page.SetContentAsync($"<!doctype html><html dir='rtl' lang='fa'><meta charset='utf-8'><style>body{{font:12pt 'Noto Sans Arabic',Tahoma,sans-serif}} table{{width:100%;border-collapse:collapse}} th,td{{border:1px solid #9aafbd;padding:7px;text-align:right}} thead{{display:table-header-group}} tr{{break-inside:avoid}} .table+.table{{break-before:page}}</style><h1>{E(report.Title)}</h1>{pdfTables}</html>");
                var pdf = await page.PdfAsync(new() { Format = "A4", Margin = new() { Top = "14mm", Bottom = "14mm", Left = "12mm", Right = "12mm" } });
                return Results.File(pdf, "application/pdf", "participants.pdf");
            }
            catch (PlaywrightException error)
            {
                logger.LogWarning("PDF rendering failed ({ErrorType}).", error.GetType().Name);
                return Error(context, csrf, "تولید PDF در دسترس نیست.", "/report", 503);
            }
            finally { PdfSlots.Release(); }
        }
        const string controls = "<div class='actions'><a class='button' href='/report?format=xlsx'>خروجی Excel</a>" +
            "<a class='button' href='/report?format=pdf'>خروجی PDF</a></div>";
        var smsRows = await db.SurveyResponses.AsNoTracking().OrderBy(row => row.ParticipantId)
            .Select(row => new { row.ParticipantId, row.CompletionSmsStatus, row.CompletionSmsAttemptedAt,
                row.CompletionSmsHttpStatus, row.CompletionSmsGatewayId, row.CompletionSmsGatewayMessage }).ToListAsync();
        var smsTable = Table(["شناسهٔ دانشجو", "نتیجهٔ درخواست", "زمان تلاش (UTC)", "کد HTTP", "شناسهٔ ارسال فراز", "پیغام فراز"],
            smsRows.Select(row => new[] { row.ParticipantId.ToString(), row.CompletionSmsStatus ?? "ارسال ثبت نشده",
                row.CompletionSmsAttemptedAt?.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                row.CompletionSmsHttpStatus?.ToString() ?? "", row.CompletionSmsGatewayId?.ToString() ?? "", row.CompletionSmsGatewayMessage ?? "" }).ToArray());
        return Panel(context, csrf, report.Title, controls +
            "<p><a href='#completion-sms'>نتیجهٔ پیامک تکمیل فرم</a></p>" + table +
            "<h2 id='completion-sms'>پیامک تکمیل فرم</h2><p>پذیرش فراز یعنی درخواست پذیرفته شده است. وضعیت تحویل در پنل فراز بررسی می‌شود.</p>" + smsTable);
    }

    private static async Task<ReportTable> ParticipantReportTable(SurveyDb db)
    {
        var people = await db.Participants.AsNoTracking().Include(row => row.Response).OrderBy(row => row.Id).ToListAsync();
        var versions = await db.Questionnaires.AsNoTracking().Where(row => row.Published).OrderBy(row => row.Id).ToListAsync();
        var questions = versions.ToDictionary(row => row.Id, Questionnaires.Read);
        questions.Add(0, Questionnaires.Original);
        var keys = questions.ToDictionary(version => version.Key, version =>
            version.Value.Select((question, index) => (question.Title,
                Occurrence: version.Value.Take(index).Count(earlier => earlier.Title == question.Title))).ToArray());
        var columns = keys.OrderBy(version => version.Key).SelectMany(version => version.Value).Distinct().ToArray();
        var columnIndex = columns.Select((key, index) => (key, index)).ToDictionary(pair => pair.key, pair => pair.index);
        string[] fields = ["شناسه", "نام", "نام خانوادگی", "نام کامل", "موبایل", "سال تولد شمسی",
            "رشته تحصیلی", "مقطع", "شغل", "نسخهٔ پرسشنامه", "وضعیت پاسخ", "زمان ثبت پاسخ (UTC)"];
        var rows = new List<string[]>();
        foreach (var person in people)
        {
            var response = person.Response;
            var version = person.QuestionnaireId ?? 0;
            string[] details = [person.Id.ToString(), person.FirstName ?? "", person.LastName ?? "", person.FullName,
                person.Phone, response?.BirthYear.ToString() ?? "", response?.Major ?? "", response?.Degree ?? "",
                response?.Job ?? "", version.ToString(), response is not null ? "تکمیل‌شده" :
                person.Expires <= DateTime.UtcNow ? "منقضی" : "در انتظار پاسخ",
                response?.CompletedAt?.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) ?? ""];
            var answers = Enumerable.Repeat("", columns.Length).ToArray();
            if (response is not null && questions.TryGetValue(version, out var items))
            {
                var choices = version == 0 ? SurveyContent.Decode(response.Answers) : response.Answers.Split(',');
                for (var index = 0; index < Math.Min(items.Length, choices.Length); index++)
                    answers[columnIndex[keys[version][index]]] =
                        items[index].Options.FirstOrDefault(option => option.Code == choices[index])?.Label ?? choices[index];
            }
            rows.Add([.. details, .. answers]);
        }
        return new("گزارش مشخصات و پاسخ‌های دانشجویان",
            [.. fields, .. columns.Select(key => key.Occurrence == 0 ? key.Title : $"{key.Title} ({key.Occurrence + 1})")], rows);
    }

    private static string Table(string[] headers, IReadOnlyList<string[]> rows)
    {
        var head = string.Concat(headers.Select(header => $"<th scope='col'>{E(header)}</th>"));
        var body = rows.Count == 0 ? $"<tr><td colspan='{headers.Length}'>داده‌ای برای نمایش نیست.</td></tr>" :
            string.Concat(rows.Select(row => "<tr>" + string.Concat(row.Select(cell => $"<td>{(E(cell))}</td>")) + "</tr>"));
        return $"<div class='table'><table><thead><tr>{head}</tr></thead><tbody>{body}</tbody></table></div>";
    }
}
