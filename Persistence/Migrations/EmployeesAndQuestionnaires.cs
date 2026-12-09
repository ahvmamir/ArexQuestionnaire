using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(SurveyDb))]
[Migration("20261209000300_EmployeesAndQuestionnaires")]
internal sealed class EmployeesAndQuestionnaires : Migration
{
    protected override void Up(MigrationBuilder migration) => migration.Sql("""
        CREATE TABLE Employees (Id INTEGER PRIMARY KEY AUTOINCREMENT, FirstName TEXT NOT NULL, LastName TEXT NOT NULL,
            NationalId TEXT NOT NULL UNIQUE, Phone TEXT NOT NULL, PasswordHash TEXT NOT NULL,
            Enabled INTEGER NOT NULL, MustChange INTEGER NOT NULL, SessionVersion TEXT NOT NULL);
        CREATE TABLE Questionnaires (Id INTEGER PRIMARY KEY AUTOINCREMENT, Content TEXT NOT NULL, Published INTEGER NOT NULL);
        CREATE UNIQUE INDEX IX_Questionnaires_Draft ON Questionnaires(Published) WHERE Published = 0;
        ALTER TABLE Participants ADD COLUMN EmployeeId INTEGER NULL REFERENCES Employees(Id);
        ALTER TABLE Participants ADD COLUMN QuestionnaireId INTEGER NULL REFERENCES Questionnaires(Id);
        CREATE INDEX IX_Participants_EmployeeId ON Participants(EmployeeId);
        """);
    protected override void Down(MigrationBuilder migration) => throw new NotSupportedException("Restore the backup.");
}
