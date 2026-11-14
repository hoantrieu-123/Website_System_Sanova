using Microsoft.EntityFrameworkCore;
using Sanova.Api;
using Sanova.Api.Data;
using Sanova.Api.Seed;

// Chế độ CLI: dotnet Sanova.Api.dll <command> [--options]. Không có command = chạy HTTP API.
var cliMode = args.Length > 0 && AdminCommands.IsCommand(args[0]);
var builder = WebApplication.CreateBuilder(cliMode ? [] : args);
builder.AddSanova();
var app = builder.Build();

if (cliMode)
{
    using var scope = app.Services.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<AdminCommands>().RunAsync(args, CancellationToken.None);
}

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<SanovaDbContext>().Database.MigrateAsync();
}

app.UseSanova();
await app.RunAsync();
return 0;

public partial class Program;
