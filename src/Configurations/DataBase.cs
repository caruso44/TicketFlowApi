using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;


namespace TicketAPI.Configuration;

public static class DataBaseConfig
{
    public static IServiceCollection AddDataBase(this IServiceCollection services,  IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
        options.UseNpgsql(configuration.GetConnectionString("Default")));
        return services;
    }
}