using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(SurveyDb))]
[Migration("20261210000400_AddSmsDeliveryTracking")]
internal sealed class AddSmsDeliveryTracking : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.AddColumn<long>("InvitationSmsGatewayId", "Participants", type: "INTEGER", nullable: true);
        migration.AddColumn<string>("InvitationSmsDeliveryStatus", "Participants", type: "TEXT", nullable: true);
        migration.AddColumn<DateTime>("InvitationSmsCheckedAt", "Participants", type: "TEXT", nullable: true);
        migration.AddColumn<string>("CompletionSmsDeliveryStatus", "SurveyResponses", type: "TEXT", nullable: true);
        migration.AddColumn<DateTime>("CompletionSmsCheckedAt", "SurveyResponses", type: "TEXT", nullable: true);
    }

    protected override void Down(MigrationBuilder migration)
    {
        migration.Sql("ALTER TABLE Participants DROP COLUMN InvitationSmsGatewayId;");
        migration.Sql("ALTER TABLE Participants DROP COLUMN InvitationSmsDeliveryStatus;");
        migration.Sql("ALTER TABLE Participants DROP COLUMN InvitationSmsCheckedAt;");
        migration.Sql("ALTER TABLE SurveyResponses DROP COLUMN CompletionSmsDeliveryStatus;");
        migration.Sql("ALTER TABLE SurveyResponses DROP COLUMN CompletionSmsCheckedAt;");
    }
}
