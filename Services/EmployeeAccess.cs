using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

internal static class EmployeeAccess
{
    internal static readonly PasswordHasher<Employee> Passwords = new();
    internal static int? Id(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    internal static Task SignIn(HttpContext context, Employee employee) =>
        context.SignInAsync(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, employee.Id.ToString()),
            new Claim(ClaimTypes.Name, employee.FirstName + " " + employee.LastName),
            new Claim(ClaimTypes.Role, "Staff"), new Claim("version", employee.SessionVersion),
            new Claim("must-change", employee.MustChange ? "yes" : "no")
        ], CookieAuthenticationDefaults.AuthenticationScheme)));
    internal static async Task Validate(CookieValidatePrincipalContext context)
    {
        if (context.Principal?.IsInRole("Staff") != true) return;
        var id = Id(context.Principal);
        var version = context.Principal.FindFirstValue("version");
        var db = context.HttpContext.RequestServices.GetRequiredService<SurveyDb>();
        if (id is null || !await db.Employees.AnyAsync(row => row.Id == id && row.Enabled && row.SessionVersion == version))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
        }
    }
}
