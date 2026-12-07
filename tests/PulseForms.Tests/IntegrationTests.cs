using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PulseForms.Api;
using PulseForms.Domain;
using PulseForms.Infrastructure;
using PulseForms.Realtime;
using PulseForms.Worker;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace PulseForms.Tests;

// Each fixture owns disposable PostgreSQL and RabbitMQ instances, never a developer's database.
public sealed class SystemFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder("rabbitmq:4.1-management-alpine").WithPortBinding(15672, true).Build();
    private WebApplication? _worker;
    private WebApplication? _realtime;
    public WebApplicationFactory<ApiAssemblyMarker> Factory { get; private set; } = null!;
    public string RealtimeUrl => _realtime!.Urls.Single();
    public string Connection => _postgres.GetConnectionString();
    public IServiceProvider WorkerServices => _worker!.Services;
    public IServiceProvider RealtimeServices => _realtime!.Services;
    public HttpClient RabbitManagement()
    {
        var uri = new Uri(_rabbit.GetConnectionString());
        var client = new HttpClient { BaseAddress = new Uri($"http://{_rabbit.Hostname}:{_rabbit.GetMappedPublicPort(15672)}") };
        client.DefaultRequestHeaders.Authorization = new("Basic", Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Uri.UnescapeDataString(uri.UserInfo))));
        return client;
    }
    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        var rabbitUri = new Uri(_rabbit.GetConnectionString());
        var config = new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "integration-test-key-only-not-a-production-secret-12345",
            ["Privacy:Key"] = "integration-test-privacy-only-not-a-production-secret-12345",
            ["ConnectionStrings:Database"] = Connection,
            ["Database:ApplyMigrations"] = "true",
            ["RabbitMq:Host"] = _rabbit.Hostname,
            ["RabbitMq:Port"] = _rabbit.GetMappedPublicPort(5672).ToString(),
            ["RabbitMq:Username"] = Uri.UnescapeDataString(rabbitUri.UserInfo.Split(':')[0]),
            ["RabbitMq:Password"] = Uri.UnescapeDataString(rabbitUri.UserInfo.Split(':')[1]),
            ["PublicOrigin"] = "https://localhost"
            ,
            ["RateLimits:AuthPerMinute"] = "1000" // Many independent test accounts share the TestServer IP.
        };
        foreach (var entry in config) Environment.SetEnvironmentVariable(entry.Key.Replace(":", "__"), entry.Value);
        Factory = new WebApplicationFactory<ApiAssemblyMarker>().WithWebHostBuilder(b => b.UseEnvironment("Integration"));
        using var client = NewClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        // Separate service hosts; each has its own DbContext/schema and its own receive endpoint.
        var wb = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Integration" });
        wb.Configuration.AddInMemoryCollection(config); wb.WebHost.UseUrls("http://127.0.0.1:0");
        wb.AddDefaults("test-worker"); wb.AddDatabase<WorkerDb>("worker"); wb.AddMessaging<WorkerDb>(x => x.AddConsumer<SurveyChangedConsumer>());
        wb.Services.AddWorkerApplication(); _worker = wb.Build(); _worker.UseDefaults(); await _worker.InitializeDatabase<WorkerDb>(); await _worker.StartAsync();
        var rb = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Integration" });
        rb.Configuration.AddInMemoryCollection(config); rb.WebHost.UseUrls("http://127.0.0.1:0");
        rb.AddDefaults("test-realtime"); rb.AddDatabase<RealtimeDb>("realtime"); rb.AddMessaging<RealtimeDb>(x => x.AddConsumer<NotificationConsumer>());
        rb.Services.AddRealtimeApplication();
        _realtime = rb.Build(); _realtime.UseDefaults(); _realtime.MapControllers(); _realtime.MapHub<NotificationsHub>("/realtime/hub"); await _realtime.InitializeDatabase<RealtimeDb>(); await _realtime.StartAsync();
    }
    public HttpClient NewClient() => Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
    public async Task DisposeAsync()
    {
        if (_realtime is not null) { await _realtime.StopAsync(); await _realtime.DisposeAsync(); }
        if (_worker is not null) { await _worker.StopAsync(); await _worker.DisposeAsync(); }
        await Factory.DisposeAsync(); await _rabbit.DisposeAsync(); await _postgres.DisposeAsync();
    }
}

[CollectionDefinition("system", DisableParallelization = true)]
public sealed class SystemCollection : ICollectionFixture<SystemFixture>;

[Collection("system")]
[Trait("Category", "Integration")]
public sealed partial class IntegrationTests(SystemFixture system)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static SurveyDefinition Definition(bool login = true) => new()
    {
        Title = "Проверка полного пути",
        RequireLogin = login,
        IsQuiz = true,
        Listed = true,
        Results = ResultVisibility.OwnerOnly,
        Questions = [new Question { Id = "q", Title = "HTTP?", Kind = QuestionKind.SingleChoice, Choices = [new("a", "GET"), new("b", "POST")], CorrectChoiceIds = ["a"] }]
    };
    private async Task<HttpClient> Account()
    {
        var client = system.NewClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new Credentials("u" + Guid.NewGuid().ToString("N")[..12], "long-integration-password"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); return client;
    }
    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync(); Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<JsonElement>(body, Json);
    }
    private async Task<(Guid Id, long Version)> Published(HttpClient owner, SurveyDefinition? definition = null)
    {
        var created = await Read(await owner.PostAsJsonAsync("/api/surveys/", definition ?? Definition()));
        var id = created.GetProperty("id").GetGuid(); var version = created.GetProperty("version").GetInt64();
        var published = await Read(await owner.PostAsJsonAsync($"/api/surveys/{id}/status", new ChangeStatus(SurveyStatus.Published, version)));
        return (id, published.GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task Response_flows_through_real_rabbit_worker_database_and_durable_notification()
    {
        using var owner = await Account(); using var voter = await Account(); var (id, _) = await Published(owner);
        var publicSurvey = await Read(await voter.GetAsync($"/api/public/{id}"));
        Assert.Empty(publicSurvey.GetProperty("definition").GetProperty("questions")[0].GetProperty("correctChoiceIds").EnumerateArray());
        var response = await Read(await voter.PostAsJsonAsync($"/api/public/{id}/responses", new SubmitAnswers([new("q", ["a"], null, null)])));
        Assert.Equal(1, response.GetProperty("score").GetInt32());
        var results = await Read(await owner.GetAsync($"/api/public/{id}/results"));
        Assert.Equal(1, results.GetProperty("totalResponses").GetInt32());
        var text = results.GetRawText(); Assert.DoesNotContain("voterKey", text); Assert.DoesNotContain("userId", text); Assert.DoesNotContain("ownerId", text);
        await Eventually(async () => { await using var scope = system.RealtimeServices.CreateAsyncScope(); return await scope.ServiceProvider.GetRequiredService<RealtimeDb>().Notifications.AnyAsync(n => n.SurveyId == id && n.Kind == "vote"); });
        await using var workerScope = system.WorkerServices.CreateAsyncScope();
        var db = workerScope.ServiceProvider.GetRequiredService<WorkerDb>();
        Assert.Equal(1, await db.Events.CountAsync(e => e.SurveyId == id && e.Kind == "vote.accepted"));
    }

    [Fact]
    public async Task Parallel_submissions_from_one_account_are_exactly_one()
    {
        using var owner = await Account(); using var voter = await Account(); var (id, _) = await Published(owner);
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => voter.PostAsJsonAsync($"/api/public/{id}/responses", new SubmitAnswers([new("q", ["a"], null, null)]))));
        Assert.Single(responses, r => r.IsSuccessStatusCode); Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        var results = await Read(await owner.GetAsync($"/api/public/{id}/results")); Assert.Equal(1, results.GetProperty("totalResponses").GetInt32());
    }

    [Fact]
    public async Task Private_results_and_owner_endpoints_reject_other_accounts()
    {
        using var owner = await Account(); using var other = await Account(); using var guest = system.NewClient(); var (id, _) = await Published(owner);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/surveys/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/public/{id}/results")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.PostAsJsonAsync($"/api/public/{id}/responses", new SubmitAnswers([new("q", ["a"], null, null)]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync("/api/admin/overview")).StatusCode);
    }

    [Fact]
    public async Task Closed_survey_rejects_response_and_stale_updates()
    {
        using var owner = await Account(); using var voter = await Account(); var (id, version) = await Published(owner);
        await Read(await owner.PostAsJsonAsync($"/api/surveys/{id}/status", new ChangeStatus(SurveyStatus.Closed, version)));
        Assert.Equal(HttpStatusCode.Conflict, (await voter.PostAsJsonAsync($"/api/public/{id}/responses", new SubmitAnswers([new("q", ["a"], null, null)]))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync($"/api/surveys/{id}", new UpdateSurvey(Definition(), version))).StatusCode);
    }

    [Fact]
    public async Task Guest_flow_and_results_after_submission_use_httponly_cookie()
    {
        using var owner = await Account(); using var guest = system.NewClient();
        var (id, _) = await Published(owner, Definition(false) with { Results = ResultVisibility.AfterSubmission });
        Assert.Equal(HttpStatusCode.Forbidden, (await guest.GetAsync($"/api/public/{id}/results")).StatusCode);
        var form = await guest.GetAsync($"/api/public/{id}"); Assert.Contains(form.Headers.GetValues("Set-Cookie"), c => c.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        await Read(await guest.PostAsJsonAsync($"/api/public/{id}/responses", new SubmitAnswers([new("q", ["b"], null, null)])));
        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync($"/api/public/{id}/results")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await guest.PostAsJsonAsync($"/api/public/{id}/responses", new SubmitAnswers([new("q", ["b"], null, null)]))).StatusCode);
    }

    [Fact]
    public async Task Worker_report_uses_lease_and_outbox_and_close_job_updates_api()
    {
        using var owner = await Account(); var deadline = DateTimeOffset.UtcNow.AddSeconds(8);
        var (id, _) = await Published(owner, Definition() with { ClosesAt = deadline, ReportMinutes = 5 });
        await Eventually(async () => { await using var scope = system.WorkerServices.CreateAsyncScope(); return await scope.ServiceProvider.GetRequiredService<WorkerDb>().Jobs.CountAsync(j => j.SurveyId == id) == 2; });
        await using (var scope = system.WorkerServices.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<WorkerDb>().Jobs.Where(j => j.SurveyId == id && j.Kind == "Report").ExecuteUpdateAsync(s => s.SetProperty(j => j.DueAt, DateTimeOffset.UtcNow.AddSeconds(-1)));
        await Eventually(async () => { await using var scope = system.RealtimeServices.CreateAsyncScope(); return await scope.ServiceProvider.GetRequiredService<RealtimeDb>().Notifications.AnyAsync(n => n.SurveyId == id && n.Kind == "report"); });
        await Eventually(async () => { var survey = await Read(await owner.GetAsync($"/api/surveys/{id}")); return survey.GetProperty("status").GetString() == "Closed"; });
    }

    [Fact]
    public async Task Replayed_business_event_does_not_duplicate_projection_or_notifications()
    {
        using var owner = await Account(); var (id, _) = await Published(owner);
        var e = new SurveyChanged(Guid.NewGuid(), id, Guid.NewGuid(), "Replay", 7, 1000, SurveyStatus.Published, true, 0, null, true, DateTimeOffset.UtcNow);
        var bus = system.Factory.Services.GetRequiredService<IBus>();
        await bus.Publish(e); await bus.Publish(e);
        await Eventually(async () => { await using var scope = system.RealtimeServices.CreateAsyncScope(); return await scope.ServiceProvider.GetRequiredService<RealtimeDb>().Notifications.AnyAsync(n => n.Id == e.EventId); });
        await using var scope2 = system.WorkerServices.CreateAsyncScope();
        Assert.Equal(1, await scope2.ServiceProvider.GetRequiredService<WorkerDb>().Events.CountAsync(x => x.Id == e.EventId));
    }

    [Fact]
    public async Task Expired_lease_is_recovered_without_double_report_with_two_workers()
    {
        using var owner = await Account(); var (id, _) = await Published(owner, Definition() with { ReportMinutes = 5 });
        await Eventually(async () => { await using var scope = system.WorkerServices.CreateAsyncScope(); return await scope.ServiceProvider.GetRequiredService<WorkerDb>().Jobs.AnyAsync(j => j.SurveyId == id && j.Kind == "Report"); });
        await using (var scope = system.WorkerServices.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<WorkerDb>().Jobs.Where(j => j.SurveyId == id && j.Kind == "Report").ExecuteUpdateAsync(s => s
                .SetProperty(j => j.Status, "Running").SetProperty(j => j.LeaseId, Guid.NewGuid()).SetProperty(j => j.LeaseUntil, DateTimeOffset.UtcNow.AddMinutes(-1)).SetProperty(j => j.Attempts, 1));
        using var second = ActivatorUtilities.CreateInstance<JobRunner>(system.WorkerServices);
        await second.StartAsync(CancellationToken.None);
        try
        {
            await Eventually(async () => { await using var scope = system.RealtimeServices.CreateAsyncScope(); return await scope.ServiceProvider.GetRequiredService<RealtimeDb>().Notifications.AnyAsync(n => n.SurveyId == id && n.Kind == "report"); });
            await Task.Delay(2500);
            await using var scope = system.RealtimeServices.CreateAsyncScope();
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<RealtimeDb>().Notifications.CountAsync(n => n.SurveyId == id && n.Kind == "report"));
        }
        finally { await second.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Uploaded_file_is_owned_by_its_respondent_and_hidden_from_public_results()
    {
        using var owner = await Account(); using var voter = await Account(); using var stranger = await Account();
        var d = Definition() with { Results = ResultVisibility.Public, Questions = [new Question { Id = "file", Title = "Работа", Kind = QuestionKind.File }] };
        var (id, _) = await Published(owner, d);
        using var content = new MultipartFormDataContent { { new ByteArrayContent("answer"u8.ToArray()), "file", "homework.txt" } };
        var upload = await Read(await voter.PostAsync($"/api/public/{id}/files/file", content));
        var fileId = upload.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await stranger.PostAsJsonAsync($"/api/public/{id}/responses", new SubmitAnswers([new("file", [], null, fileId)]))).StatusCode);
        await Read(await voter.PostAsJsonAsync($"/api/public/{id}/responses", new SubmitAnswers([new("file", [], null, fileId)])));
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync($"/api/surveys/{id}/files/{fileId}")).StatusCode);
        var download = await owner.GetAsync($"/api/surveys/{id}/files/{fileId}"); Assert.Equal("answer", await download.Content.ReadAsStringAsync());
        var result = await Read(await stranger.GetAsync($"/api/public/{id}/results")); Assert.Empty(result.GetProperty("questions")[0].GetProperty("files").EnumerateArray());
    }

    [Fact]
    public async Task Poison_message_retries_then_moves_to_error_queue()
    {
        var bus = system.Factory.Services.GetRequiredService<IBus>();
        await bus.Publish(new SurveyChanged(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null!, 0, 1, SurveyStatus.Published, false, 0, null, false, DateTimeOffset.UtcNow));
        using var management = system.RabbitManagement();
        await Eventually(async () =>
        {
            var response = await management.GetAsync("/api/queues/%2F/survey-changed_error");
            if (!response.IsSuccessStatusCode) return false;
            var queue = await response.Content.ReadFromJsonAsync<JsonElement>(); return queue.TryGetProperty("messages", out var count) && count.GetInt32() > 0;
        });
    }

    private static async Task Eventually(Func<Task<bool>> condition)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        while (!await condition()) await Task.Delay(250, deadline.Token);
    }
}
