using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(SurveyDb))]
[Migration("20261209000400_CorrectIncomeOptions")]
internal sealed class CorrectIncomeOptions : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        INSERT INTO Questionnaires (Id, Content, Published)
        SELECT -1, '[{"Title":"چقدر به یادگیری بازارهای مالی و کسب درآمد دلاری علاقه داری؟","Options":[{"Code":"VeryHigh","Label":"خیلی زیاد"},{"Code":"InterestedButDontKnowHow","Label":"علاقه دارم، اما نمی‌دونم از کجا شروع کنم"},{"Code":"NotEnoughInfo","Label":"هنوز اطلاعات کافی ندارم"},{"Code":"WantToLearnMore","Label":"دوست دارم بیشتر با این حوزه آشنا بشم"}]},{"Title":"در حال حاضر به کدام ابزار دسترسی داری؟","Options":[{"Code":"Smartphone","Label":"گوشی هوشمند"},{"Code":"LaptopOrPC","Label":"لپ‌تاپ یا کامپیوتر"},{"Code":"Both","Label":"هر دو"}]},{"Title":"روزانه چقدر می‌تونی برای یادگیری یک مهارت درآمدساز زمان اختصاص بدی؟","Options":[{"Code":"LessThan30Min","Label":"کمتر از ۳۰ دقیقه"},{"Code":"Between30MinAnd1Hour","Label":"۳۰ دقیقه تا یک ساعت"},{"Code":"Between1And2Hours","Label":"یک تا دو ساعت"},{"Code":"MoreThan2Hours","Label":"بیشتر از دو ساعت"}]},{"Title":"چقدر با بازارهای مالی آشنایی داری؟","Options":[{"Code":"None","Label":"هیچ آشنایی ندارم"},{"Code":"BasicInfo","Label":"اطلاعات اولیه دارم"},{"Code":"PreviouslyTrained","Label":"قبلاً آموزش دیدم"},{"Code":"TradingExperience","Label":"تجربه معامله‌گری دارم"}]},{"Title":"مهم‌ترین انگیزه تو برای ورود به این حوزه چیه؟","Options":[{"Code":"FinancialIndependence","Label":"رسیدن به استقلال مالی"},{"Code":"IncomeAlongWithStudy","Label":"کسب درآمد در کنار تحصیل"},{"Code":"SkillForFutureCareer","Label":"داشتن یک مهارت برای آینده شغلی"},{"Code":"DollarIncomeSource","Label":"ایجاد یک منبع درآمد دلاری"},{"Code":"CapitalPreservation","Label":"حفظ ارزش سرمایه"}]},{"Title":"در حال حاضر درآمد شخصی ماهانه شما در چه محدوده‌ای قرار داره؟","Options":[{"Code":"LessThan5M","Label":"کمتر از ۵ میلیون تومان"},{"Code":"Between5MAnd15M","Label":"۵ تا ۱۵ میلیون تومان"},{"Code":"Between15MAnd30M","Label":"۱۵ تا ۳۰ میلیون تومان"},{"Code":"Between30MAnd50M","Label":"۳۰ تا ۵۰ میلیون تومان"},{"Code":"MoreThan50M","Label":"بیش از ۵۰ میلیون تومان"},{"Code":"PreferNotToSay","Label":"ترجیح میدهم پاسخ ندهم"}]}]', 1
        WHERE NOT EXISTS (SELECT 1 FROM Questionnaires WHERE Published = 1);

        WITH active AS (
            SELECT Id, Content FROM Questionnaires WHERE Published = 1 ORDER BY Id DESC LIMIT 1
        ), revised AS (
            SELECT json_set(a.Content, '$[' || q.key || '].Options', json('[{"Code":"LessThan5M","Label":"کمتر از ۵ میلیون تومان"},{"Code":"Between5MAnd15M","Label":"۵ تا ۱۵ میلیون تومان"},{"Code":"Between15MAnd30M","Label":"۱۵ تا ۳۰ میلیون تومان"},{"Code":"Between30MAnd50M","Label":"۳۰ تا ۵۰ میلیون تومان"},{"Code":"MoreThan50M","Label":"بیش از ۵۰ میلیون تومان"},{"Code":"PreferNotToSay","Label":"ترجیح میدهم پاسخ ندهم"}]')) AS Content,
                   a.Content AS Previous
            FROM active a, json_each(a.Content) q
            WHERE a.Id > 0 AND json_extract(q.value, '$.Title') = 'در حال حاضر درآمد شخصی ماهانه شما در چه محدوده‌ای قرار داره؟'
            LIMIT 1
        )
        INSERT INTO Questionnaires (Content, Published)
        SELECT Content, 1 FROM revised WHERE json(Content) <> json(Previous);

        UPDATE Questionnaires
        SET Content = json_set(Content, (
            SELECT '$[' || q.key || '].Options' FROM json_each(Questionnaires.Content) q
            WHERE json_extract(q.value, '$.Title') = 'در حال حاضر درآمد شخصی ماهانه شما در چه محدوده‌ای قرار داره؟' LIMIT 1
        ), json('[{"Code":"LessThan5M","Label":"کمتر از ۵ میلیون تومان"},{"Code":"Between5MAnd15M","Label":"۵ تا ۱۵ میلیون تومان"},{"Code":"Between15MAnd30M","Label":"۱۵ تا ۳۰ میلیون تومان"},{"Code":"Between30MAnd50M","Label":"۳۰ تا ۵۰ میلیون تومان"},{"Code":"MoreThan50M","Label":"بیش از ۵۰ میلیون تومان"},{"Code":"PreferNotToSay","Label":"ترجیح میدهم پاسخ ندهم"}]'))
        WHERE Published = 0 AND EXISTS (
            SELECT 1 FROM json_each(Questionnaires.Content) q WHERE json_extract(q.value, '$.Title') = 'در حال حاضر درآمد شخصی ماهانه شما در چه محدوده‌ای قرار داره؟'
        );
        """);

    protected override void Down(MigrationBuilder migration) =>
        throw new NotSupportedException("Restore the database backup before reverting this migration.");
}
