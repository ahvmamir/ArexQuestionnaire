using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(SurveyDb))]
[Migration("20261210000500_AddInvitationSmsDiagnostics")]
internal sealed class AddInvitationSmsDiagnostics : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.AddColumn<DateTime>("InvitationSmsAttemptedAt", "Participants", type: "TEXT", nullable: true);
        migration.AddColumn<int>("InvitationSmsHttpStatus", "Participants", type: "INTEGER", nullable: true);
        migration.AddColumn<string>("InvitationSmsGatewayMessage", "Participants", type: "TEXT", nullable: true);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.Sql("ALTER TABLE Participants DROP COLUMN InvitationSmsAttemptedAt;");
        migration.Sql("ALTER TABLE Participants DROP COLUMN InvitationSmsHttpStatus;");
        migration.Sql("ALTER TABLE Participants DROP COLUMN InvitationSmsGatewayMessage;");
    }
}
