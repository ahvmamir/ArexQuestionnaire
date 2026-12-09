using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(SurveyDb))]
[Migration("20261209000200_SeparateSurveyResponses")]
internal sealed class SeparateSurveyResponses : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        ALTER TABLE Participants ADD COLUMN FirstName TEXT NULL;
        ALTER TABLE Participants ADD COLUMN LastName TEXT NULL;
        CREATE TABLE SurveyResponses (
            ParticipantId INTEGER NOT NULL PRIMARY KEY REFERENCES Participants (Id) ON DELETE CASCADE,
            BirthYear INTEGER NOT NULL, Major TEXT NOT NULL, Degree TEXT NOT NULL, Job TEXT NOT NULL,
            Answers TEXT NOT NULL, CompletedAt TEXT NULL
        );
        INSERT INTO SurveyResponses (ParticipantId, BirthYear, Major, Degree, Job, Answers)
        SELECT Id, BirthYear, Major, Degree, Job, Answers FROM Participants WHERE Answers IS NOT NULL;
        ALTER TABLE Participants DROP COLUMN BirthYear;
        ALTER TABLE Participants DROP COLUMN Major;
        ALTER TABLE Participants DROP COLUMN Degree;
        ALTER TABLE Participants DROP COLUMN Job;
        ALTER TABLE Participants DROP COLUMN Answers;
        """);

    protected override void Down(MigrationBuilder migration) =>
        throw new NotSupportedException("Restore the database backup before reverting this migration.");
}

