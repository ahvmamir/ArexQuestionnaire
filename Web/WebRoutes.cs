using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using static WebPages;

internal static partial class WebRoutes
{
    internal static void Map(WebApplication app)
    {
        app.MapGet("/", () => Results.Redirect("/participants"));
        app.MapGet("/login", (HttpContext context, IAntiforgery csrf) => Page("ورود", Form(csrf, context, "/login",
            Field("username", "نام کاربری") + Field("password", "رمز عبور", "password"), "ورود")));
        app.MapPost("/login", async (HttpContext context, IAntiforgery csrf, SurveyDb db) =>
        {
            var data = await context.Request.ReadFormAsync();
            var role = new[] { "Admin" }.FirstOrDefault(candidate =>
                app.Configuration[$"Accounts:{candidate}:Username"] is { Length: > 0 } username &&
                app.Configuration[$"Accounts:{candidate}:Password"] is { Length: >= 12 } password &&
                data["username"] == username && CryptographicOperations.FixedTimeEquals(
                    SHA256.HashData(Encoding.UTF8.GetBytes(data["password"].ToString())), SHA256.HashData(Encoding.UTF8.GetBytes(password))));
            var usernameValue = RegistrationService.Digits(data["username"].ToString().Trim());
            var employee = role is null ? await db.Employees.AsNoTracking().SingleOrDefaultAsync(row => row.NationalId == usernameValue && row.Enabled) : null;
            if (employee is not null && EmployeeAccess.Passwords.VerifyHashedPassword(employee, employee.PasswordHash,
                RegistrationService.Digits(data["password"].ToString())) != PasswordVerificationResult.Failed)
            {
                await EmployeeAccess.SignIn(context, employee);
                return Results.Redirect(employee.MustChange ? "/password" : "/participants/new");
            }
            if (role is null)
                return Page("ورود", "<p role='alert'>نام کاربری یا رمز عبور درست نیست.</p>" + Form(csrf, context, "/login",
                    Field("username", "نام کاربری") + Field("password", "رمز عبور", "password"), "ورود"), 401);
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, data["username"].ToString()), new Claim(ClaimTypes.Role, role)], CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignInAsync(new ClaimsPrincipal(identity));
            return Results.Redirect("/dashboard");
        }).RequireRateLimiting("login");
        app.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync();
            return Results.Redirect("/login");
        }).RequireAuthorization();


        app.MapGet("/password", (HttpContext context, IAntiforgery csrf) => PasswordPage(context, csrf)).RequireAuthorization("Staff");
        app.MapPost("/password", async (HttpContext context, IAntiforgery csrf, SurveyDb db) =>
        {
            var form = await context.Request.ReadFormAsync();
            var password = RegistrationService.Digits(form["password"].ToString());
            var employee = await db.Employees.FindAsync(EmployeeAccess.Id(context.User));
            if (employee is null || !employee.Enabled || !employee.MustChange)
                return Results.Redirect("/participants/new");
            if (password.Length is < 8 or > 120 || password.Any(c => c is < '0' or > '9') ||
                password == employee.NationalId || password != RegistrationService.Digits(form["confirm"].ToString()))
                return PasswordPage(context, csrf, true);
            var hash = EmployeeAccess.Passwords.HashPassword(employee, password);
            var version = Guid.NewGuid().ToString("N");
            var changed = await db.Employees.Where(row => row.Id == employee.Id && row.Enabled && row.MustChange && row.SessionVersion == employee.SessionVersion)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.PasswordHash, hash)
                    .SetProperty(row => row.MustChange, false).SetProperty(row => row.SessionVersion, version));
            if (changed != 1) return Results.Redirect("/login");
            employee.MustChange = false;
            employee.SessionVersion = version;
            await EmployeeAccess.SignIn(context, employee);
            return Results.Redirect("/participants/new");
        }).RequireAuthorization("Staff");
        MapSurvey(app);
    }

    private static IResult PasswordPage(HttpContext context, IAntiforgery csrf, bool error = false) =>
        Page("تغییر رمز اولیه", (error ? "<p role='alert'>رمز و تکرار آن باید یکسان، حداقل ۸ رقم و متفاوت از کد ملی باشد.</p>" : "") +
            Form(csrf, context, "/password", Field("password", "رمز عددی جدید", "password") +
                Field("confirm", "تکرار رمز", "password"), "تغییر رمز"), error ? 400 : 200);

    private static partial void MapSurvey(WebApplication app);
}


