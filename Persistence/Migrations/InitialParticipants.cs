using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(SurveyDb))]
[Migration("20261209000100_InitialParticipants")]
internal sealed class InitialParticipants : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE IF NOT EXISTS Participants (
            Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, FullName TEXT NOT NULL, Phone TEXT NOT NULL,
            TokenHash TEXT NOT NULL, Expires TEXT NOT NULL, Delivery TEXT NOT NULL, BirthYear INTEGER NOT NULL,
            Major TEXT NOT NULL, Degree TEXT NOT NULL, Job TEXT NOT NULL, Answers TEXT NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS IX_Participants_Phone ON Participants (Phone);
        CREATE UNIQUE INDEX IF NOT EXISTS IX_Participants_TokenHash ON Participants (TokenHash);
        """);

    protected override void Down(MigrationBuilder migration) =>
        throw new NotSupportedException("Restore the database backup to return to the unversioned schema.");
}

