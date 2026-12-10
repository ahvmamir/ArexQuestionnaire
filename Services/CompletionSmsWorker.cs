using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;

internal sealed class CompletionSmsWorker(IServiceScopeFactory scopeFactory, ILogger<CompletionSmsWorker> logger) : BackgroundService
{
    private const int BatchSize = 16;
    private readonly Channel<bool> notifications = Channel.CreateBounded<bool>(1);

    internal void Notify() => notifications.Writer.TryWrite(true);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Notify();
        await foreach (var _ in notifications.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                if (await SendPendingAsync(stoppingToken))
                    Notify();
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(error, "Could not process survey completion messages.");
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
                Notify();
            }
        }
    }

    private async Task<bool> SendPendingAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SurveyDb>();
        var sms = scope.ServiceProvider.GetRequiredService<InvitationSms>();
        var pending = await db.SurveyResponses.AsNoTracking()
            .Where(response => response.CompletionSmsStatus == RegistrationService.Pending)
            .Join(db.Participants, response => response.ParticipantId, person => person.Id,
                (response, person) => new { response.ParticipantId, person.Phone })
            .OrderBy(item => item.ParticipantId).Take(BatchSize).ToArrayAsync(stoppingToken);

        foreach (var item in pending)
        {
            stoppingToken.ThrowIfCancellationRequested();
            var response = db.SurveyResponses.Where(row => row.ParticipantId == item.ParticipantId);
            // Claim before calling the gateway. An interrupted or ambiguous attempt must not be sent twice.
            var attemptedAt = DateTime.UtcNow;
            var claimed = await response.Where(row => row.CompletionSmsStatus == RegistrationService.Pending)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.CompletionSmsStatus, InvitationSms.Unknown)
                    .SetProperty(row => row.CompletionSmsAttemptedAt, attemptedAt), stoppingToken);
            if (claimed == 0)
                continue;

            var result = await sms.SendCompletionAsync(item.Phone);
            await response.ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.CompletionSmsStatus, result.Status)
                .SetProperty(row => row.CompletionSmsHttpStatus, result.HttpStatus)
                .SetProperty(row => row.CompletionSmsGatewayId, result.GatewayId)
                .SetProperty(row => row.CompletionSmsGatewayMessage, result.GatewayMessage));
            if (result.Status is not (InvitationSms.Accepted or InvitationSms.Preview))
                logger.LogWarning("Survey completion SMS status for participant {ParticipantId}: {Status}", item.ParticipantId, result.Status);
        }

        return pending.Length == BatchSize;
    }
}
