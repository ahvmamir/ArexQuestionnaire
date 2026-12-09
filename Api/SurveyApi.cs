using Microsoft.AspNetCore.Antiforgery;

internal sealed record FormOption(string Code, string Label);
internal sealed record FormQuestion(string Field, string Label, FormOption[] Options);

internal static class SurveyApi
{
    internal static void Map(WebApplication app)
    {
        MapVersionTwo(app);
        var api = app.MapGroup("/api/v1");
        api.MapGet("/csrf", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var token = antiforgery.GetAndStoreTokens(context);
            return new { token = token.RequestToken, header = token.HeaderName };
        });
        var register = api.MapGroup("/register");
        register.MapPost("", async (RegisterInput input, RegistrationService service, HttpContext context) =>
        {
            var (status, result) = await service.RegisterAsync(input, EmployeeAccess.Id(context.User), legacyApi: true);
            return result is null
                ? Results.Problem(statusCode: status, title: status == 409 ? "شماره تکراری" : status == 422 ? "از API نسخه ۲ برای پرسشنامه منتشرشده استفاده کنید" : "اطلاعات نامعتبر")
                : Results.Json(result, statusCode: 201);
        }).RequireAuthorization().Produces<InvitationResult>(201).ProducesProblem(400).ProducesProblem(409);

        register.MapPost("/{id:int}/invite", async (int id, RegistrationService service, HttpContext context) =>
            await service.RetryAsync(id, EmployeeAccess.Id(context.User)) is { } invitation ? Results.Ok(invitation) :
            Results.Problem(statusCode: 409, title: "دعوت قابل صدور نیست"))
            .RequireAuthorization().Produces<InvitationResult>().ProducesProblem(409);

        register.MapGet("", (RegistrationService service, HttpContext context) => service.ListAsync(EmployeeAccess.Id(context.User))).RequireAuthorization();
        register.MapGet("/validate-token", async (string token, RegistrationService service) =>
        {
            var state = await service.InvitationAsync(token);
            return state is null || state.Expires <= DateTime.UtcNow
                ? Results.Problem(statusCode: 404, title: "دعوت نامعتبر یا منقضی است")
                : Results.Ok(state);
        }).Produces<InvitationState>().ProducesProblem(404);

        register.MapPost("/complete-form", async (string token, CompleteInput input, RegistrationService service) =>
        {
            var result = await service.CompleteAsync(token, input);
            return result switch
            {
                Submission.Saved => Results.NoContent(),
                Submission.Invalid => Results.Problem(statusCode: 400, title: "اطلاعات فرم نامعتبر"),
                Submission.Completed => Results.Problem(statusCode: 409, title: "فرم قبلاً تکمیل شده"),
                _ => Results.Problem(statusCode: 404, title: "دعوت نامعتبر یا منقضی است")
            };
        }).Produces(204).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);

        api.MapGet("/questions", () =>
        {
            string[] fields = ["financialMarketInterest", "availableDevice", "dailyLearningTime",
                "financialMarketFamiliarity", "motivation", "monthlyIncome"];
            return SurveyContent.Questions.Select((question, index) => new FormQuestion(fields[index], question.Title,
                question.Options.Select((label, choice) => new FormOption(SurveyContent.Code(index, choice), label)).ToArray())).ToArray();
        });

        var report = api.MapGroup("/report").RequireAuthorization(policy => policy.RequireRole("Admin"));
        report.MapGet("", (RegistrationService service) => service.ReportAsync());
        report.MapGet("/{id:int}", async (int id, RegistrationService service) =>
            (await service.ReportAsync(id)).SingleOrDefault() is { } response ? Results.Ok(response) : Results.NotFound())
            .Produces<ParticipantReport>().Produces(404);
    }
    private static void MapVersionTwo(WebApplication app)
    {
        var api = app.MapGroup("/api/v2");
        api.MapPost("/register", async (RegisterInput input, HttpContext context, RegistrationService service) =>
        {
            var (status, result) = await service.RegisterAsync(input, EmployeeAccess.Id(context.User));
            return result is null ? Results.Problem(statusCode: status) : Results.Json(result, statusCode: 201);
        }).RequireAuthorization();
        api.MapGet("/survey/{token}", async (string token, RegistrationService service, SurveyDb db) =>
        {
            var state = await service.InvitationAsync(token);
            return state is null || state.Expires <= DateTime.UtcNow ? Results.NotFound() :
                Results.Ok(new { state.Completed, state.Expires, Questions = await Questionnaires.ForInvitation(db, state.QuestionnaireId) });
        });
        api.MapPost("/survey/{token}", async (string token, VersionedSubmission input, RegistrationService service) =>
        {
            if (input.Answers is null) return Results.BadRequest();
            var data = new CompleteInput(input.BirthYear, input.FieldOfStudy, input.EducationLevel, input.Job, null, null, null, null, null, null);
            return (await service.CompleteAsync(token, data, input.Answers)) switch
            {
                Submission.Saved => Results.NoContent(),
                Submission.Invalid => Results.BadRequest(),
                Submission.Completed => Results.Conflict(),
                _ => Results.NotFound()
            };
        });
    }

    private sealed record VersionedSubmission(int BirthYear, string? FieldOfStudy, string? EducationLevel, string? Job, string?[]? Answers);
}
