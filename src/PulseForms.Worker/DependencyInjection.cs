namespace PulseForms.Worker;

public static class DependencyInjection
{
    public static IServiceCollection AddWorkerApplication(this IServiceCollection services)
    {
        services.AddScoped<SurveyProjectionStore>(); services.AddScoped<JobStore>(); services.AddScoped<JobExecutor>(); services.AddScoped<JobScheduler>();
        services.AddScoped<CloseJobHandler>(); services.AddScoped<ReportJobHandler>(); services.AddHostedService<JobRunner>(); return services;
    }
}

