using System.Net;
using Microsoft.AspNetCore.Antiforgery;

internal static class WebPages
{
    private const string BrandLogo = "<img src='/arex-logo.png' alt='آرکس تیم'>";
    internal static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
    internal static string RowAction(string destination, string label) =>
        $" data-row-href='{E(destination)}' tabindex='0' aria-label='{E(label)}'";

    internal static string Field(string name, string label, string type = "text", string? value = null, int maxLength = 120, bool autofocus = false, string? icon = null)
    {
        var input = $"<input name='{name}' type='{type}' value='{E(value)}' maxlength='{maxLength}' required{(autofocus ? " autofocus" : "")}>";
        return FieldLabel(label, input, icon);
    }

    private static string FieldLabel(string label, string control, string? icon) =>
        icon is null
            ? $"<label>{E(label)}{control}</label>"
            : $"""
                <label class="icon-field">
                    <span>{E(label)}</span>
                    <span class="field-control">
                        <span class="field-icon" data-icon="{E(icon)}" aria-hidden="true"></span>
                        {control}
                    </span>
                </label>
                """;

    internal static string Form(IAntiforgery csrf, HttpContext context, string path, string fields, string button, bool customButton = false)
    {
        var tokens = csrf.GetAndStoreTokens(context);
        return $"<form method='post' action='{E(path)}'><input type='hidden' name='{E(tokens.FormFieldName)}' value='{E(tokens.RequestToken)}'>{fields}{(customButton ? "" : $"<button>{E(button)}</button>")}</form>";
    }
    private static string SelectField(string name, string label, IEnumerable<string> options, string? selected, string icon, Func<string, string>? display = null)
    {
        var choices = string.Concat(options.Select(option =>
            $"<option value='{E(option)}'{(option == selected ? " selected" : "")}>{E(display?.Invoke(option) ?? option)}</option>"));
        return FieldLabel(label, $"<select name='{name}' required><option value=''>انتخاب کنید</option>{choices}</select>", icon);
    }

    internal static IResult SurveyForm(IAntiforgery csrf, HttpContext context, string token, string fullName, Question[] questions, IFormCollection? previous = null)
    {
        var year = RegistrationService.CurrentBirthYear;
        var years = Enumerable.Range(year - 120, 121).Reverse().Select(value => value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var fields = $"<section data-step aria-labelledby='student-greeting'><h2 id='student-greeting'>سلام {E(fullName)}</h2>" +
            SelectField("year", "سال تولد شمسی", years, RegistrationService.Digits(previous?["year"].ToString() ?? ""), "calendar",
                value => string.Concat(value.Select(digit => (char)('۰' + digit - '0')))) +
            "<div class='field-pair'>" + Field("major", "رشته تحصیلی", value: previous?["major"], maxLength: 150, icon: "book") +
            SelectField("degree", "مقطع", ["زیر دیپلم", "دیپلم", "کاردانی", "کارشناسی", "کارشناسی ارشد", "دکتری", "سایر"], previous?["degree"], "graduation") + "</div>" +
            SelectField("job", "شغل", ["دانش‌آموز", "دانشجو", "کارمند", "شغل آزاد", "خانه‌دار", "بازنشسته", "جویای کار", "سایر"], previous?["job"], "briefcase") + "</section>";
        fields += string.Concat(questions.Select((question, index) => SurveyStep(question, index, previous?[$"q{index}"].ToString())));
        fields += "<div class='step-actions' hidden><button type='button' data-prev>قبلی</button><button type='button' data-next>بعدی</button><button type='submit' data-submit>ثبت پاسخ‌ها</button></div><noscript><button type='submit'>ثبت پاسخ‌ها</button></noscript>";
        var note = previous is null ? "" : "<p role='alert'>سال تولد و همه فیلدها و پاسخ‌ها را بررسی کنید.</p>";
        var progress = $"<div class='progress' hidden aria-live='polite'><span></span><progress max='{questions.Length + 1}' value='1'></progress></div>";
        var form = Form(csrf, context, $"/survey/{token}", fields, "ثبت پاسخ‌ها", customButton: true);
        return SurveyDocument("پرسشنامه آرکس تیم", "clipboard",
            $"<div id='wizard'>{progress}{note}{form}</div>", previous is null ? 200 : 400);
    }

    private static IResult SurveyDocument(string title, string icon, string body, int status = 200) =>
        Document(title, $"""
            <main id="content">
                <section class="survey-card" aria-labelledby="survey-title">
                    <header class="survey-card-header">
                        <h1 id="survey-title">
                            <span class="survey-title-icon" data-icon="{E(icon)}" aria-hidden="true"></span>
                            <span>{E(title)}</span>
                        </h1>
                        <div class="brand">{BrandLogo}</div>
                    </header>
                    {body}
                </section>
            </main>
            """, "public survey", status);

    private static string SurveyStep(Question question, int index, string? previous)
    {
        var options = string.Concat(question.Options.Select(option =>
            $"<label class='option'><input type='radio' name='q{index}' value='{E(option.Code)}' required {(previous == option.Code ? "checked" : "")}>{E(option.Label)}</label>"));
        return $"""
            <section data-step>
                <fieldset>
                    <legend class="survey-question">
                        <span class="survey-question-title">
                            <span class="field-icon" data-icon="{SurveyQuestionIcon(question)}" aria-hidden="true"></span>
                            <span>{E(question.Title)}</span>
                        </span>
                    </legend>
                    {options}
                </fieldset>
            </section>
            """;
    }

    private static string SurveyQuestionIcon(Question question)
    {
        foreach (var option in question.Options)
        {
            var icon = option.Code switch
            {
                "InterestedButDontKnowHow" or "WantToLearnMore" => "book",
                "Smartphone" or "LaptopOrPC" => "devices",
                "LessThan30Min" or "Between30MinAnd1Hour" => "clock",
                "BasicInfo" or "TradingExperience" => "chart",
                "FinancialIndependence" or "SkillForFutureCareer" => "target",
                "LessThan5M" or "PreferNotToSay" => "wallet",
                _ => null
            };
            if (icon is not null)
                return icon;
        }

        return "question";
    }

    internal static IResult? SurveyState(InvitationState? person)
    {
        if (person is null)
            return Page("لینک در دسترس نیست", "<p>لینک نامعتبر است یا مهلت آن پایان یافته است.</p>", 404);
        if (person.Completed)
        {
            var paragraphs = string.Concat(SurveyContent.Completion.Split('\n').Select(line => $"<p>{E(line)}</p>"));
            return SurveyDocument("پاسخ‌های شما ثبت شد", "check-circle", $"""
                <section class="survey-completion">
                    <img class="survey-trading-illustration" src="/survey-trading-illustration.png" width="382" height="317" alt="" decoding="async">
                    <div class="survey-completion-copy">
                        {paragraphs}
                        <a class="button telegram-button" data-icon="telegram" href="https://t.me/dollarclub_arex" rel="noreferrer"><span>کانال <bdi dir="ltr">Arex</bdi> در تلگرام</span></a>
                        <p class="destination"><bdi dir="ltr">t.me/dollarclub_arex</bdi><br>در صورت محدودیت دسترسی، ممکن است برای باز کردن تلگرام به فیلترشکن نیاز داشته باشید.</p>
                    </div>
                </section>
                """);
        }
        return person.Expires <= DateTime.UtcNow
            ? Page("لینک در دسترس نیست", "<p>مهلت این دعوت پایان یافته است.</p>", 404)
            : null;
    }
    internal static IResult Panel(HttpContext context, IAntiforgery csrf, string title, string body, int status = 200, bool showHeading = true)
    {
        context.Response.Headers["Referrer-Policy"] = "same-origin";
        (string Path, string Label)[] menu =
            [("/participants/new", "افزودن دانشجو"), ("/participants", "سوابق ثبت"), ("/report", "گزارش")];
        var home = menu[0].Path;
        var links = string.Concat(menu.Select(item =>
            $"<a href='{item.Path}' {(context.Request.Path.Value == item.Path ? "aria-current='page'" : "")} data-icon='{NavigationIcon(item.Path)}'>{item.Label}</a>"));
        var logout = Form(csrf, context, "/logout", "", "خروج از حساب");
        var heading = showHeading ? $"<h1>{E(title)}</h1>" : "";
        var chrome = $"""
            <aside class="sidebar" id="sidebar"><a class="brand" href="{home}">{BrandLogo}</a><nav aria-label="منوی اصلی">{links}</nav></aside>
            <div class="workspace"><header class="toolbar">
            <div class="navigation"><button type="button" class="icon" data-menu aria-controls="sidebar" aria-expanded="false" aria-label="منو" data-icon="menu"></button>
            <a class="icon" href="{home}" data-back aria-label="بازگشت" data-icon="back"></a><a href="{home}">خانه</a><span aria-hidden="true">‹</span><span>{E(title)}</span></div>
            <div class="account"><details><summary aria-label="حساب کاربری" data-icon="account"><span>{E(context.User.Identity?.Name)}</span></summary>{logout}</details>
            <details><summary aria-label="گزینه‌ها" data-icon="more"></summary><a href="{home}">صفحهٔ اصلی</a></details></div></header>
            <main id="content">{heading}{body}</main></div>
            """;
        return Document(title, chrome, "panel", status);
    }

    private static string NavigationIcon(string path) => path switch
    {
        "/dashboard" => "dashboard",
        "/employees" => "people",
        "/participants/new" => "plus",
        "/participants" => "list",
        "/questions" => "question",
        _ => "report"
    };

    internal static IResult LoginPage(HttpContext context, IAntiforgery csrf, bool invalid = false)
    {
        const string fields = """
            <label class="icon-field">
                <span>نام کاربری</span>
                <span class="field-control">
                    <span class="field-icon" data-icon="account" aria-hidden="true"></span>
                    <input name="username" type="text" autocomplete="username" autocapitalize="none" spellcheck="false" dir="auto" maxlength="120" required>
                </span>
            </label>
            <label class="icon-field">
                <span>رمز عبور</span>
                <span class="field-control">
                    <span class="field-icon" data-icon="lock" aria-hidden="true"></span>
                    <input name="password" type="password" autocomplete="current-password" maxlength="120" required>
                </span>
            </label>
            """;
        var notice = invalid ? "<p class='login-error' role='alert'>نام کاربری یا رمز عبور درست نیست.</p>" : "";
        var form = Form(csrf, context, "/login", notice + fields, "ورود");
        return Document("ورود", $"""
            <main id="content" class="login-card">
                <header class="login-heading">
                    <div class="brand">{BrandLogo}</div>
                    <h1>ورود به پنل</h1>
                </header>
                {form}
            </main>
            """, "public login", invalid ? StatusCodes.Status401Unauthorized : StatusCodes.Status200OK);
    }

    internal static IResult Page(string title, string body, int status = 200) =>
        Document(title, $"<main id='content'><header class='brand'>{BrandLogo}</header><h1>{E(title)}</h1>{body}</main>", "public", status);

    private static IResult Document(string title, string body, string layout, int status) =>
        Results.Content($"""
            <!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{E(title)} | آرکس تیم</title><link rel="stylesheet" href="/arex.css?v=13"><script src="/arex.js?v=9" defer></script></head>
            <body class="{layout}"><a class="skip" href="#content">رفتن به محتوا</a>{body}</body></html>
            """, "text/html; charset=utf-8", statusCode: status);
}




