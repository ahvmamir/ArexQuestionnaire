using Microsoft.EntityFrameworkCore;

internal sealed class SmsDeliveryWorker(IServiceScopeFactory scopeFactory, ILogger<SmsDeliveryWorker> logger) : BackgroundService
{
    private static readonly string[] FinalStatuses = ["delivered", "send-failure", "delivery-failure", "blacklist"];
    private const int BatchSize = 12;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await UpdateAsync(stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(error, "Could not update SMS delivery reports.");
            }
        }
    }

    private async Task UpdateAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var reports = scope.ServiceProvider.GetRequiredService<FarazDeliveryReports>();
        if (!reports.Enabled)
            return;

        var db = scope.ServiceProvider.GetRequiredService<SurveyDb>();
        var recent = DateTime.UtcNow.AddDays(-2);
        var due = DateTime.UtcNow.AddMinutes(-1);
        var invitations = await db.Participants.AsNoTracking().Where(row => row.InvitationSmsGatewayId != null &&
            row.Expires >= recent.AddDays(7) &&
            (row.InvitationSmsCheckedAt == null || row.InvitationSmsCheckedAt <= due) &&
            (row.InvitationSmsDeliveryStatus == null || !FinalStatuses.Contains(row.InvitationSmsDeliveryStatus)))
            .OrderBy(row => row.InvitationSmsCheckedAt).ThenBy(row => row.Id).Take(BatchSize)
            .Select(row => new { row.Id, GatewayId = row.InvitationSmsGatewayId!.Value }).ToListAsync(cancellationToken);
        var completions = await db.SurveyResponses.AsNoTracking().Where(row => row.CompletionSmsGatewayId != null &&
            row.CompletionSmsAttemptedAt >= recent && (row.CompletionSmsCheckedAt == null || row.CompletionSmsCheckedAt <= due) &&
            (row.CompletionSmsDeliveryStatus == null || !FinalStatuses.Contains(row.CompletionSmsDeliveryStatus)))
            .OrderBy(row => row.CompletionSmsCheckedAt).ThenBy(row => row.ParticipantId).Take(BatchSize)
            .Select(row => new { row.ParticipantId, GatewayId = row.CompletionSmsGatewayId!.Value }).ToListAsync(cancellationToken);

        foreach (var item in invitations)
        {
            var status = await reports.GetStatusAsync(item.GatewayId, cancellationToken);
            var checkedAt = DateTime.UtcNow;
            await db.Participants.Where(row => row.Id == item.Id && row.InvitationSmsGatewayId == item.GatewayId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.InvitationSmsCheckedAt, checkedAt)
                    .SetProperty(row => row.InvitationSmsDeliveryStatus, row => status ?? row.InvitationSmsDeliveryStatus),
                    cancellationToken);
        }

        foreach (var item in completions)
        {
            var status = await reports.GetStatusAsync(item.GatewayId, cancellationToken);
            var checkedAt = DateTime.UtcNow;
            await db.SurveyResponses.Where(row => row.ParticipantId == item.ParticipantId && row.CompletionSmsGatewayId == item.GatewayId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.CompletionSmsCheckedAt, checkedAt)
                    .SetProperty(row => row.CompletionSmsDeliveryStatus, row => status ?? row.CompletionSmsDeliveryStatus),
                    cancellationToken);
        }
    }
}
