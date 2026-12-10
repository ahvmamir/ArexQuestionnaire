internal sealed class Participant
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string Phone { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public DateTime Expires { get; set; }
    public string Delivery { get; set; } = "";
    public int? EmployeeId { get; set; }
    public int? QuestionnaireId { get; set; }
    public SurveyResponse? Response { get; set; }
    public DateTime? InvitationSmsAttemptedAt { get; set; }
    public int? InvitationSmsHttpStatus { get; set; }
    public string? InvitationSmsGatewayMessage { get; set; }
    public long? InvitationSmsGatewayId { get; set; }
    public string? InvitationSmsDeliveryStatus { get; set; }
    public DateTime? InvitationSmsCheckedAt { get; set; }
}
