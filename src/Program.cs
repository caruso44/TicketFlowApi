using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Endpoints;
using TicketAPI.Configuration; 
using TicketAPI.Cli;

DotNetEnv.Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApiDocumentation();
builder.Services.AddDataBase(builder.Configuration);
builder.Services.AddEmail(builder.Configuration);
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddRateLimitAndThrottling(builder.Configuration);
builder.Services.AddTicketQueue(builder.Configuration);
builder.Services.AddAuthorization();
var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    if (args.Contains("--seed"))
    {
        await DbSeeder.SeedAsync(db);
        return;
    }

    if (args.Contains("create-admin"))
    {
        Environment.ExitCode = await CreateAdminCommand.RunAsync(
            args, db, app.Configuration.GetValue<int>("Auth:BcryptCost"));
        return;
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "TicketFlow API");
        options.EnablePersistAuthorization();   
    });
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
if (app.Configuration.GetValue("RateLimit:Enabled", true))
    app.UseRateLimiter();

app.MapOrganizationEndpoints();
app.MapUserEndpoints();
app.MapTicketEndpoints();
app.MapMessageEndpoints();
app.MapLoginEndpoints();
app.MapQueueStatsEndpoint();

app.Run();
