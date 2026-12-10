using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(SurveyDb))]
[Migration("20261210000100_AddCompletionSmsStatus")]
internal sealed class AddCompletionSmsStatus : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.AddColumn<string>(name: "CompletionSmsStatus", table: "SurveyResponses", type: "TEXT", nullable: true);
        migration.CreateIndex(name: "IX_SurveyResponses_CompletionSmsStatus", table: "SurveyResponses", column: "CompletionSmsStatus");
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.DropIndex(name: "IX_SurveyResponses_CompletionSmsStatus", table: "SurveyResponses");
        migration.Sql("ALTER TABLE SurveyResponses DROP COLUMN CompletionSmsStatus;");
    }
}
