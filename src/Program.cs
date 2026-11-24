using Microsoft.EntityFrameworkCore;
using TicketAPI.Data;
using TicketAPI.Endpoints;

DotNetEnv.Env.TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    // Com --seed, popula o banco e encerra sem subir o servidor.
    if (args.Contains("--seed"))
    {
        await DbSeeder.SeedAsync(db);
        return;
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
        options.SwaggerEndpoint("/openapi/v1.json", "TicketFlow API"));
}

app.UseHttpsRedirection();

app.MapOrganizationEndpoints();
app.MapUserEndpoints();
app.MapTicketEndpoints();
app.MapMessageEndpoints();

app.Run();
