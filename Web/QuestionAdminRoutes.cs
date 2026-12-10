using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using static WebPages;

internal static partial class AdminRoutes
{
    private static string OrderForm(HttpContext context, IAntiforgery csrf, Questionnaire? draft, Questionnaire? active) =>
        "<div hidden id='question-order'>" + Form(csrf, context, "/questions/change-order",
            $"<input type='hidden' name='draft' value='{draft?.Id ?? 0}'><input type='hidden' name='revision' value='{Revision(draft, active)}'>" +
            "<input type='hidden' name='from'><input type='hidden' name='to'><input type='hidden' name='operation'>", "ذخیره ترتیب") + "</div>";

    private static string OrderActions(int index, int count) =>
        $"<button type='button' class='secondary compact' data-icon='up' data-to='{index - 1}' aria-label='انتقال سؤال به بالا' {(index == 0 ? "disabled" : "")}></button>" +
        $"<button type='button' class='secondary compact' data-icon='down' data-to='{index + 1}' aria-label='انتقال سؤال به پایین' {(index == count - 1 ? "disabled" : "")}></button>" +
        $"<button  type='button' class='danger compact' data-icon='delete' data-remove aria-label='حذف سؤال' {(count == 1 ? "disabled" : "")}></button>";

    private static async Task<(Questionnaire? Draft, List<Question>? Questions)> ReadDraft(SurveyDb db, IFormCollection form)
    {
        var draft = await db.Questionnaires.AsNoTracking().SingleOrDefaultAsync(row => !row.Published);
        var active = await Questionnaires.Active(db);
        if (!int.TryParse(form["draft"], out var expected) || (draft?.Id ?? 0) != expected || Revision(draft, active) != form["revision"])
            return (null, null);
        return (draft, Questionnaires.Read(draft ?? active).ToList());
    }

    private static IResult Stale(HttpContext context, IAntiforgery csrf) =>
        Error(context, csrf, "پرسشنامه تغییر کرده است. دوباره صفحه را باز کنید.", "/questions", 409);

    private static async Task<IResult> ChangeOrder(HttpContext context, IAntiforgery csrf, SurveyDb db)
    {
        var form = await context.Request.ReadFormAsync();
        var (draft, questions) = await ReadDraft(db, form);
        if (questions is null) return Stale(context, csrf);
        if (!int.TryParse(form["from"], out var from) || from < 0 || from >= questions.Count)
            return Error(context, csrf, "شماره سؤال معتبر نیست.", "/questions", 400);
        var operation = form["operation"].ToString();
        if (operation == "delete" && questions.Count > 1)
            questions.RemoveAt(from);
        else if (operation == "move" && int.TryParse(form["to"], out var to) && to >= 0 && to < questions.Count)
        {
            if (from == to) return Results.Redirect("/questions");
            var item = questions[from];
            questions.RemoveAt(from);
            questions.Insert(to, item);
        }
        else return Error(context, csrf, "برای انتشار، پرسشنامه باید دست‌کم یک سؤال داشته باشد.", "/questions", 400);
        return await StoreDraft(context, csrf, db, draft, questions);
    }

    private static async Task<IResult> QuestionHistory(HttpContext context, IAntiforgery csrf, SurveyDb db, RegistrationService service)
    {
        var published = await db.Questionnaires.AsNoTracking().Where(row => row.Published).OrderByDescending(row => row.Id).ToListAsync();
        var responses = (await service.ReportAsync()).ToLookup(row => row.QuestionnaireId);
        var groups = published.Cast<Questionnaire?>().Append(null);
        var versions = string.Concat(groups.Select((row, index) =>
        {
            var id = row?.Id ?? 0;
            var title = row is null ? "نسخهٔ اولیه" : $"نسخهٔ {id}";
            var current = index == 0 ? " · فعال" : "";
            var items = string.Concat(Questionnaires.Read(row).Select(question => $"<li><strong>{E(question.Title)}</strong><ul>" +
                string.Concat(question.Options.Select(option => $"<li>{E(option.Label)}</li>")) + "</ul></li>"));
            return $"<details class='version-card'><summary>{title}{current} · {responses[row?.Id].Count()} پاسخ</summary>" +
                $"<p><a class='button secondary' data-icon='report' href='/report/answers?version={id}'>گزارش نسخه</a></p><ol>{items}</ol></details>";
        }));
        return Panel(context, csrf, "تاریخچهٔ پرسشنامه", "<a class='button secondary' data-icon='back' href='/questions'>بازگشت به پرسش‌ها</a>" + versions);
    }
}
