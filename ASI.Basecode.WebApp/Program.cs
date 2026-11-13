using System.IO;
using ASI.Basecode.Data;
using ASI.Basecode.WebApp;
using ASI.Basecode.WebApp.Extensions.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

var appBuilder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    ContentRootPath = Directory.GetCurrentDirectory(),
});

appBuilder.WebHost.UseIISIntegration();

appBuilder.Logging
    .AddConfiguration(appBuilder.Configuration.GetLoggingSection())
    .AddConsole()
    .AddDebug();

var configurer = new StartupConfigurer(appBuilder.Configuration);
configurer.ConfigureServices(appBuilder.Services);

var app = appBuilder.Build();

configurer.ConfigureApp(app, app.Environment);

// Bring the database up to the shape the student features need (safe to run on every start).
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AttendxDbContext>();
        SchemaUpdater.Apply(db, scope.ServiceProvider.GetRequiredService<ILogger<AttendxDbContext>>());
    }
    catch (System.Exception ex)
    {
        app.Logger.LogWarning(ex, "Schema check skipped: {Message}", ex.Message);
    }

    // Existing accounts predate security questions. In development (or when explicitly enabled)
    // fill their missing answers with the temporary answer "TEST" so the recovery flow is testable.
    if (app.Configuration.GetValue<bool>("Security:BackfillLegacyRecoveryAnswers"))
    {
        try
        {
            var seeder = scope.ServiceProvider.GetRequiredService<ASI.Basecode.Services.Services.LegacyRecoveryAnswerSeeder>();
            seeder.Seed();
        }
        catch (System.Exception ex)
        {
            app.Logger.LogWarning(ex, "Recovery-answer backfill skipped: {Message}", ex.Message);
        }
    }
}


app.MapControllerRoute(
    name: "login",
    pattern: "Account/Login",
    defaults: new { controller = "Account", action = "Login" });

app.MapControllerRoute(
    name: "landing",
    pattern: "",
    defaults: new { controller = "Home", action = "Landing" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}");
app.MapControllers();
app.MapRazorPages();

// Run application
app.Run();
