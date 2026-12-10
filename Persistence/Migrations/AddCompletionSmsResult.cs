using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(SurveyDb))]
[Migration("20261210000200_AddCompletionSmsResult")]
internal sealed class AddCompletionSmsResult : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.AddColumn<DateTime>("CompletionSmsAttemptedAt", "SurveyResponses", type: "TEXT", nullable: true);
        migration.AddColumn<int>("CompletionSmsHttpStatus", "SurveyResponses", type: "INTEGER", nullable: true);
        migration.AddColumn<long>("CompletionSmsGatewayId", "SurveyResponses", type: "INTEGER", nullable: true);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.Sql("ALTER TABLE SurveyResponses DROP COLUMN CompletionSmsAttemptedAt;");
        migration.Sql("ALTER TABLE SurveyResponses DROP COLUMN CompletionSmsHttpStatus;");
        migration.Sql("ALTER TABLE SurveyResponses DROP COLUMN CompletionSmsGatewayId;");
    }
}
