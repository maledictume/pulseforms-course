using Microsoft.AspNetCore.Identity;
namespace PulseForms.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApiApplication(this IServiceCollection services)
    {
        services.AddHttpContextAccessor(); services.AddControllers().AddApplicationPart(typeof(ApiAssemblyMarker).Assembly);
        services.AddScoped<SurveyStore>(); services.AddScoped<ResultsStore>(); services.AddScoped<SurveyWriter>();
        services.AddScoped<SurveyService>(); services.AddScoped<ResponseService>(); services.AddScoped<FileService>();
        services.AddScoped<ResultsService>(); services.AddScoped<CatalogService>(); services.AddScoped<AdminService>();
        services.AddScoped<AuthService>(); services.AddScoped<JwtTokenService>(); services.AddScoped<RespondentIdentity>();
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>(); return services;
    }
}
