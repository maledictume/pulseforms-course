using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PulseForms.Api;
using PulseForms.Domain;
using PulseForms.Realtime;
using PulseForms.Worker;
namespace PulseForms.Tests;

public sealed partial class IntegrationTests
{
    [Fact]
    public async Task Controller_contract_keeps_cookie_location_validation_and_archive()
    {
        using var owner = await Account();
        var created = await owner.PostAsJsonAsync("/api/surveys", Definition());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var survey = await Read(created); var id = survey.GetProperty("id").GetGuid();
        Assert.Equal($"/api/surveys/{id}", created.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync($"/api/surveys/{id}", new { version = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/surveys/{id}")).StatusCode);
        Assert.Equal("Archived", (await Read(await owner.GetAsync($"/api/surveys/{id}"))).GetProperty("status").GetString());
    }
    [Fact]
    public async Task Failed_jobs_keep_attempts_and_active_close_leases_survive_votes()
    {
        await using var scope = system.WorkerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WorkerDb>(); var scheduler = scope.ServiceProvider.GetRequiredService<JobScheduler>();
        var id = Guid.NewGuid(); var due = DateTimeOffset.UtcNow.AddHours(1); var token = Guid.NewGuid();
        var report = new Job { SurveyId = id, Kind = "Report", Status = "Failed", Attempts = 5, DueAt = due };
        var close = new Job { SurveyId = id, Kind = "Close", Status = "Running", Attempts = 2, DueAt = due, LeaseId = token, LeaseUntil = due };
        db.Jobs.AddRange(report, close); await db.SaveChangesAsync();
        var e = new SurveyChanged(Guid.NewGuid(), id, Guid.NewGuid(), "Q", 1, 2, SurveyStatus.Published, true, 5, due, true, DateTimeOffset.UtcNow);
        await scheduler.Schedule(e, "Report", due, CancellationToken.None); await scheduler.Schedule(e, "Close", due, CancellationToken.None); await db.SaveChangesAsync();
        Assert.Equal("Failed", report.Status); Assert.Equal(5, report.Attempts);
        Assert.Equal("Running", close.Status); Assert.Equal(token, close.LeaseId); Assert.Equal(2, close.Attempts);
    }
    private sealed class RecordingSender : INotificationSender
    {
        public int Sent; public bool Fail;
        public Task Send(Guid userId, NotificationDto notification, CancellationToken ct)
        {
            if (Fail) throw new IOException("Temporary transport failure");
            Sent++; return Task.CompletedTask;
        }
    }
    [Fact]
    public async Task Delivery_waits_for_commit_and_retries_transport_failure()
    {
        // Isolate dispatch assertions from the fixture's live delivery worker and unrelated notifications.
        await using var postgres = new Testcontainers.PostgreSql.PostgreSqlBuilder("postgres:17-alpine").Build();
        await postgres.StartAsync();
        var options = new DbContextOptionsBuilder<RealtimeDb>().UseNpgsql(postgres.GetConnectionString(), p => p.MigrationsHistoryTable("__EFMigrationsHistory", "realtime")).Options;
        await using var writer = new RealtimeDb(options); await using var reader = new RealtimeDb(options);
        await writer.Database.MigrateAsync();
        var id = Guid.NewGuid(); var sender = new RecordingSender();
        var dispatcher = new NotificationDispatcher(reader, sender, TimeProvider.System);
        await using (var tx = await writer.Database.BeginTransactionAsync())
        {
            writer.Notifications.Add(new Notification { Id = id, UserId = Guid.NewGuid(), SurveyId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow });
            writer.Deliveries.Add(new NotificationDelivery { Id = id, DueAt = DateTimeOffset.UtcNow }); await writer.SaveChangesAsync();
            // Other transactions cannot see either record, so no external send can occur.
            await dispatcher.Dispatch(CancellationToken.None); Assert.Equal(0, sender.Sent);
            await tx.CommitAsync();
        }
        sender.Fail = true; await dispatcher.Dispatch(CancellationToken.None);
        reader.ChangeTracker.Clear(); var delivery = await reader.Deliveries.SingleAsync(d => d.Id == id);
        Assert.Null(delivery.DeliveredAt); Assert.Equal(1, delivery.Attempts);
        sender.Fail = false; delivery.DueAt = DateTimeOffset.UtcNow.AddSeconds(-1); await reader.SaveChangesAsync(); reader.ChangeTracker.Clear();
        await dispatcher.Dispatch(CancellationToken.None);
        Assert.Equal(1, sender.Sent); Assert.NotNull((await reader.Deliveries.SingleAsync(d => d.Id == id)).DeliveredAt);
        var rolledBackId = Guid.NewGuid();
        await using (var tx = await writer.Database.BeginTransactionAsync())
        {
            writer.Notifications.Add(new Notification { Id = rolledBackId, UserId = Guid.NewGuid(), SurveyId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow });
            writer.Deliveries.Add(new NotificationDelivery { Id = rolledBackId, DueAt = DateTimeOffset.UtcNow });
            await writer.SaveChangesAsync(); await tx.RollbackAsync();
        }
        Assert.False(await dispatcher.Dispatch(CancellationToken.None)); Assert.Equal(1, sender.Sent);
        Assert.False(await reader.Notifications.AnyAsync(n => n.Id == rolledBackId));
    }
    [Fact]
    public async Task Results_are_paged_and_csv_is_aggregated_and_formula_safe()
    {
        using var owner = await Account(); var (id, _) = await Published(owner, Definition() with { IsQuiz = false, Questions = [new Question { Id = "t", Title = "Text", Kind = QuestionKind.ShortText }] });
        await using (var scope = system.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApiDb>();
            for (var i = 0; i < 105; i++) db.Submissions.Add(new Submission { SurveyId = id, VoterKey = Guid.NewGuid().ToString(), AnswersJson = JsonSerializer.Serialize(new[] { new Answer("t", [], i == 0 ? "=SUM(A1)" : $"text-{i:000}", null) }) });
            var survey = await db.Surveys.SingleAsync(s => s.Id == id); survey.ResponseCount = 105; await db.SaveChangesAsync();
        }
        var first = await Read(await owner.GetAsync($"/api/public/{id}/results?pageSize=100"));
        var last = await Read(await owner.GetAsync($"/api/public/{id}/results?page=2&pageSize=100"));
        Assert.Equal(100, first.GetProperty("questions")[0].GetProperty("texts").GetArrayLength());
        Assert.Equal(5, last.GetProperty("questions")[0].GetProperty("texts").GetArrayLength());
        Assert.Equal(105, last.GetProperty("questions")[0].GetProperty("textsTotal").GetInt32());
        var csv = await owner.GetStringAsync($"/api/surveys/{id}/export"); Assert.Contains("'=SUM(A1)", csv); Assert.DoesNotContain("voterKey", csv);
    }

    [Fact]
    public async Task Api_worker_database_signalr_and_receipt_preserve_correlation_and_trace_context()
    {
        using var owner = await Account(); using var voter = await Account();
        var (surveyId, _) = await Published(owner);
        var me = await Read(await owner.GetAsync("/api/auth/me"));
        var user = new UserDto(me.GetProperty("id").GetGuid(), me.GetProperty("login").GetString()!, "User");
        using var apiScope = system.Factory.Services.CreateScope();
        var token = apiScope.ServiceProvider.GetRequiredService<JwtTokenService>().Create(user);
        using var http = new HttpClient(new SocketsHttpHandler { ActivityHeadersPropagator = null }) { BaseAddress = new Uri(system.RealtimeUrl) };
        http.DefaultRequestHeaders.Authorization = new("Bearer", token.Value);
        using var negotiate = await http.PostAsync("/realtime/hub/negotiate?negotiateVersion=1", null);
        var connection = await Read(negotiate);
        using var socket = new ClientWebSocket(); socket.Options.SetRequestHeader("Authorization", "Bearer " + token.Value);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await socket.ConnectAsync(new Uri(system.RealtimeUrl.Replace("http://", "ws://") + "/realtime/hub?id=" + Uri.EscapeDataString(connection.GetProperty("connectionToken").GetString()!)), timeout.Token);
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"), WebSocketMessageType.Text, true, timeout.Token);
        var correlation = "course-" + Guid.NewGuid().ToString("N");
        voter.DefaultRequestHeaders.Add("X-Correlation-ID", correlation);
        var submitted = await voter.PostAsJsonAsync($"/api/public/{surveyId}/responses", new SubmitAnswers([new("q", ["a"], null, null)]));
        Assert.True(submitted.IsSuccessStatusCode); Assert.Equal(correlation, submitted.Headers.GetValues("X-Correlation-ID").Single());
        var buffer = new byte[16384]; var pending = ""; JsonElement notification = default;
        while (notification.ValueKind == JsonValueKind.Undefined)
        {
            var chunk = await socket.ReceiveAsync(buffer, timeout.Token); Assert.NotEqual(WebSocketMessageType.Close, chunk.MessageType);
            pending += Encoding.UTF8.GetString(buffer, 0, chunk.Count);
            int delimiter;
            while ((delimiter = pending.IndexOf('\u001e')) >= 0)
            {
                var frame = pending[..delimiter]; pending = pending[(delimiter + 1)..];
                if (string.IsNullOrEmpty(frame)) continue;
                using var json = JsonDocument.Parse(frame);
                if (json.RootElement.TryGetProperty("target", out var target) && target.GetString() == "notification") notification = json.RootElement.GetProperty("arguments")[0].Clone();
            }
        }
        Assert.Equal(surveyId, notification.GetProperty("surveyId").GetGuid());
        Assert.Equal(correlation, notification.GetProperty("correlationId").GetString());
        var parent = notification.GetProperty("traceParent").GetString()!; Assert.Matches("^00-[0-9a-f]{32}-[0-9a-f]{16}-0[01]$", parent);
        var eventId = notification.GetProperty("id").GetGuid();
        http.DefaultRequestHeaders.Add("traceparent", parent); http.DefaultRequestHeaders.Add("X-Correlation-ID", correlation);
        var receipt = await http.PostAsync($"/realtime/inbox/{eventId}/received", null);
        Assert.Equal(HttpStatusCode.NoContent, receipt.StatusCode);
        Assert.Equal(parent.Substring(3, 32), receipt.Headers.GetValues("X-Trace-ID").Single());
        await using var scope = system.RealtimeServices.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<RealtimeDb>();
        var delivery = await db.Deliveries.AsNoTracking().SingleAsync(d => d.Id == eventId);
        Assert.Equal(correlation, delivery.CorrelationId); Assert.NotNull(delivery.ReceivedAt);
        var again = await http.PostAsync($"/realtime/inbox/{eventId}/received", null); Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal(delivery.ReceivedAt, (await db.Deliveries.AsNoTracking().SingleAsync(d => d.Id == eventId)).ReceivedAt);
        using var stranger = new HttpClient { BaseAddress = new Uri(system.RealtimeUrl) };
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.PostAsync("/realtime/hub/negotiate?negotiateVersion=1", null)).StatusCode);
        var otherToken = apiScope.ServiceProvider.GetRequiredService<JwtTokenService>().Create(new UserDto(Guid.NewGuid(), "other", "User"));
        stranger.DefaultRequestHeaders.Authorization = new("Bearer", otherToken.Value);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/realtime/inbox/{eventId}/received", null)).StatusCode);
    }
}

