using System.Text.Json;
using Microsoft.EntityFrameworkCore;

internal sealed record QuestionOption(string Code, string Label);
internal sealed record Question(string Title, QuestionOption[] Options);
internal static class Questionnaires
{
    internal static readonly Question[] Original = SurveyContent.Questions.Select((q, i) =>
        new Question(q.Title, q.Options.Select((label, j) => new QuestionOption(SurveyContent.Code(i, j), label)).ToArray())).ToArray();
    internal static Question[] Read(Questionnaire? row) => row is null ? Original : JsonSerializer.Deserialize<Question[]>(row.Content)!;
    internal static string Write(Question[] items) => JsonSerializer.Serialize(items);
    internal static Task<Questionnaire?> Active(SurveyDb db) =>
        db.Questionnaires.AsNoTracking().Where(q => q.Published).OrderByDescending(q => q.Id).FirstOrDefaultAsync();
    internal static async Task<Question[]> ForInvitation(SurveyDb db, int? id) =>
        Read(id is null ? null : await db.Questionnaires.FindAsync(id));
}
