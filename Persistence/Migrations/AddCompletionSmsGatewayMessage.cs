using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(SurveyDb))]
[Migration("20261210000300_AddCompletionSmsGatewayMessage")]
internal sealed class AddCompletionSmsGatewayMessage : Migration
{
    protected override void Up(MigrationBuilder migration) =>
        migration.AddColumn<string>("CompletionSmsGatewayMessage", "SurveyResponses", type: "TEXT", nullable: true);

    protected override void Down(MigrationBuilder migration) =>
        migration.Sql("ALTER TABLE SurveyResponses DROP COLUMN CompletionSmsGatewayMessage;");
}
