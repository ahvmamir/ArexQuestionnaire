using Microsoft.EntityFrameworkCore;

internal sealed class SurveyDb(DbContextOptions<SurveyDb> options) : DbContext(options)
{
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Questionnaire> Questionnaires => Set<Questionnaire>();
    public DbSet<Participant> Participants => Set<Participant>();
    public DbSet<SurveyResponse> SurveyResponses => Set<SurveyResponse>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Participant>().HasIndex(row => row.Phone).IsUnique();
        builder.Entity<Participant>().HasIndex(row => row.TokenHash).IsUnique();
        builder.Entity<SurveyResponse>().HasKey(row => row.ParticipantId);
        builder.Entity<SurveyResponse>().HasIndex(row => row.CompletionSmsStatus);
        builder.Entity<Participant>().HasOne(row => row.Response).WithOne()
            .HasForeignKey<SurveyResponse>(row => row.ParticipantId);
    }
}

