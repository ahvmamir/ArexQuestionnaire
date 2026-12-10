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
        app.MapGet("/", () => Results.Redirect("/participants/new"));
        app.MapGet("/login", (HttpContext context, IAntiforgery csrf) => LoginPage(context, csrf));
        app.MapPost("/login", async (HttpContext context, IAntiforgery csrf) =>
        {
            var data = await context.Request.ReadFormAsync();
            var valid = app.Configuration["Accounts:Admin:Username"] is { Length: > 0 } username &&
                app.Configuration["Accounts:Admin:Password"] is { Length: >= 12 } password &&
                data["username"] == username && CryptographicOperations.FixedTimeEquals(
                    SHA256.HashData(Encoding.UTF8.GetBytes(data["password"].ToString())), SHA256.HashData(Encoding.UTF8.GetBytes(password)));
            if (!valid)
                return LoginPage(context, csrf, invalid: true);
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, data["username"].ToString()), new Claim(ClaimTypes.Role, "Admin")], CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignInAsync(new ClaimsPrincipal(identity));
            return Results.Redirect("/participants/new");
        }).RequireRateLimiting("login");
        app.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync();
            return Results.Redirect("/login");
        }).RequireAuthorization();

        MapSurvey(app);
    }

    private static partial void MapSurvey(WebApplication app);
}


