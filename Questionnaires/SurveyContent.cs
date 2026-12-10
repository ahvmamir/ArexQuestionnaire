internal static class SurveyContent
{
    internal const string Invite = """
        دانشجوی عزیز خوشحالیم که به خانواده آرکس تیم پیوستید
        آرکس تیم مسیری متفاوت برای اینده شغلی شما در نظر داره

        برای تکمیل اطلاعات خود وارد لینک زیر بشید
        """;

    internal const string TelegramChannel = "https://t.me/dollarclub_arex";

    internal const string CompletionSms = """
        دانشجوی عزیز
        تو اولین قدم مسیر رشد و یادگیری رو برداشتی

        از اینجا به بعد قراره با آموزش و همراهی ما ، قدم به قدم با دنیای بازار های مالی آشنا بشی
        فقط کافیه وارد کانال تلگرامی زیر بشی تا علاوه بر دانلود مدرک سمینار بتونی اولین دلار زندگیت رو بدست بیاری
        @dollarclub_arex

        آرکس تیم
        """;

    internal const string Completion = """
        پاسخ‌های شما نقطه شروعی برای شناخت مسیر ورود به دنیای بازارهای مالی هستند.
        برای شروع این مسیر، داشتن سرمایه زیاد یا دانش تخصصی قبلی الزامی نیست.
        با استفاده از امکانات فعلی، اختصاص زمان مناسب و یادگیری مستمر، می‌توانید مهارت‌های موردنیاز این حوزه را به‌تدریج توسعه دهید.
        آنچه می‌تواند شانس موفقیت شما را افزایش دهد، آموزش اصولی، تمرین هدفمند، مدیریت سرمایه و کنترل ریسک است.
        کسب درآمد دلاری یک مهارت قابل یادگیری است، نه یک اتفاق شانسی؛ البته رسیدن به درآمد مستلزم زمان، تجربه و پذیرش ریسک است.
        شما هم می‌توانید مسیر یادگیری و ساخت اولین درآمد دلاری خود را آغاز کنید.
        آماده ای اولین قدم رو برداری؟
        """;

    internal static readonly (string Title, string[] Options)[] Questions =
    [
        ("چقدر به یادگیری بازارهای مالی و کسب درآمد دلاری علاقه داری؟",
            ["خیلی زیاد", "علاقه دارم، اما نمی‌دونم از کجا شروع کنم", "هنوز اطلاعات کافی ندارم", "دوست دارم بیشتر با این حوزه آشنا بشم"]),
        ("در حال حاضر به کدام ابزار دسترسی داری؟",
            ["گوشی هوشمند", "لپ‌تاپ یا کامپیوتر", "هر دو"]),
        ("روزانه چقدر می‌تونی برای یادگیری یک مهارت درآمدساز زمان اختصاص بدی؟",
            ["کمتر از ۳۰ دقیقه", "۳۰ دقیقه تا یک ساعت", "یک تا دو ساعت", "بیشتر از دو ساعت"]),
        ("چقدر با بازارهای مالی آشنایی داری؟",
            ["هیچ آشنایی ندارم", "اطلاعات اولیه دارم", "قبلاً آموزش دیدم", "تجربه معامله‌گری دارم"]),
        ("مهم‌ترین انگیزه تو برای ورود به این حوزه چیه؟",
            ["رسیدن به استقلال مالی", "کسب درآمد در کنار تحصیل", "داشتن یک مهارت برای آینده شغلی", "ایجاد یک منبع درآمد دلاری", "حفظ ارزش سرمایه"]),
        ("در حال حاضر درآمد شخصی ماهانه شما در چه محدوده‌ای قرار داره؟",
            ["در حال حاضر درآمد شخصی ندارم", "کمتر از ۵ میلیون تومان", "۵ تا کمتر از ۱۵ میلیون تومان",
             "۱۵ تا کمتر از ۳۰ میلیون تومان", "۳۰ تا ۵۰ میلیون تومان", "بیش از ۵۰ میلیون تومان", "ترجیح می‌دهم پاسخ ندهم"])
    ];
    private static readonly string[][] LegacyCodes =
    [
        ["VeryHigh", "InterestedButDontKnowHow", "NotEnoughInfo", "WantToLearnMore"],
        ["Smartphone", "LaptopOrPC", "Both"],
        ["LessThan30Min", "Between30MinAnd1Hour", "Between1And2Hours", "MoreThan2Hours"],
        ["None", "BasicInfo", "PreviouslyTrained", "TradingExperience"],
        ["FinancialIndependence", "IncomeAlongWithStudy", "SkillForFutureCareer", "DollarIncomeSource", "CapitalPreservation"],
        ["NoIncome", "LessThan5M", "Between5MAnd15M", "Between15MAnd30M", "Between30MAnd50M", "MoreThan50M", "PreferNotToSay"]
    ];

    internal static string Code(int question, int choice) => LegacyCodes[question][choice];
    internal static string Label(int question, string code)
    {
        var choice = Array.IndexOf(LegacyCodes[question], code);
        return choice >= 0 ? Questions[question].Options[choice] : code;
    }

    internal static bool IsValid(int question, string? code) => LegacyCodes[question].Contains(code);
    internal static string[] Decode(string value) =>
        value.Split(',').Select((code, index) => int.TryParse(code, out var oldIndex) ? Code(index, oldIndex) : code).ToArray();
}


