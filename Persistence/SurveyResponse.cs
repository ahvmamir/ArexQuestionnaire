internal sealed class SurveyResponse
{
    public int ParticipantId { get; set; }
    public int BirthYear { get; set; }
    public string Major { get; set; } = "";
    public string Degree { get; set; } = "";
    public string Job { get; set; } = "";
    public string Answers { get; set; } = "";
    public DateTime? CompletedAt { get; set; }
    public string? CompletionSmsStatus { get; set; }
    public DateTime? CompletionSmsAttemptedAt { get; set; }
    public int? CompletionSmsHttpStatus { get; set; }
    public long? CompletionSmsGatewayId { get; set; }
    public string? CompletionSmsGatewayMessage { get; set; }
    public string? CompletionSmsDeliveryStatus { get; set; }
    public DateTime? CompletionSmsCheckedAt { get; set; }
}
