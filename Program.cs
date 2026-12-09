using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.HttpOverrides;


using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var directory = builder.Configuration["DataDirectory"] ?? Path.Combine(builder.Environment.ContentRootPath, "data");
Directory.CreateDirectory(directory);
var protection = builder.Services.AddDataProtection().SetApplicationName("ArexQuestionnaire")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(directory, "keys")));
if (OperatingSystem.IsWindows() && !builder.Environment.IsDevelopment()) protection.ProtectKeysWithDpapi();
var database = Path.Combine(directory, "arex.db");
builder.Services.AddDbContext<SurveyDb>(options => options.UseSqlite($"Data Source={database}"));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Events.OnValidatePrincipal = EmployeeAccess.Validate;
    options.LoginPath = "/login";
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = 401;
        else context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = 403;
        return Task.CompletedTask;
    };
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddAuthorization(options => { options.AddPolicy("Staff", policy => policy.RequireRole("Staff")); options.AddPolicy("Admin", policy => policy.RequireRole("Admin")); });
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.Configure<ForwardedHeadersOptions>(options => options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
builder.Services.AddAntiforgery();
builder.Services.AddHttpClient<InvitationSms>(client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddOpenApi("v1");
var app = builder.Build();
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<SurveyDb>().Database.MigrateAsync();

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();

app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next(context);
});
app.UseStaticFiles();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.User.HasClaim("must-change", "yes") &&
        !new[] { "/password", "/logout", "/api/v1/csrf" }.Contains(context.Request.Path.Value, StringComparer.OrdinalIgnoreCase) &&
        !context.Request.Path.StartsWithSegments("/survey"))
    {
        if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = 403;
        else context.Response.Redirect("/password");
        return;
    }
    await next(context);
});
app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method) &&
        !await context.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(context))
    {
        context.Response.StatusCode = 400;
        if (context.Request.Path.StartsWithSegments("/api"))
            await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 400, Title = "Invalid antiforgery token" });
        return;
    }
    await next(context);
});
if (app.Environment.IsDevelopment()) app.MapOpenApi();
WebRoutes.Map(app);
AdminRoutes.Map(app);
SurveyApi.Map(app);
app.Run();





