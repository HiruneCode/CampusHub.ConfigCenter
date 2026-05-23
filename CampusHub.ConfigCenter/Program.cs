using CampusHub.ConfigCenter.Configuration;
using CampusHub.ConfigCenter.Middleware;
using CampusHub.ConfigCenter.Models;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSwaggerGen();
builder.Services.AddOpenApi();

builder.Configuration.Sources.Clear();
builder.Configuration
    .SetBasePath(builder.Environment.ContentRootPath)
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
    .AddXmlFile("portal.xml", optional: false, reloadOnChange: true)
    .AddIniFile("notifications.ini", optional: false, reloadOnChange: true)
    .AddTextFile("customsettings.txt", optional: false, reloadOnChange: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args)
    .AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Notifications:Sender"] = "memory-notifications@campushub.local",
        ["FeatureFlags:InMemoryDiagnostics"] = "true"
    });

builder.Services.Configure<PortalOptions>(builder.Configuration.GetSection("Portal"));
builder.Services.Configure<NotificationOptions>(builder.Configuration.GetSection("Notifications"));

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseMiddleware<PortalHeaderMiddleware>();

app.MapGet("/", () => Results.Ok(new
{
    Application = "CampusHub.ConfigCenter",
    Description = "Configuration diagnostics center for college portal",
    Routes = new[]
    {
        "/config/raw",
        "/config/section/portal",
        "/config/tree?section=Portal",
        "/config/connection",
        "/config/providers",
        "/config/custom",
        "/config/bind",
        "/config/options",
        "/config/effective"
    }
}));

app.MapGet("/config/raw", (IConfiguration configuration) => Results.Ok(ReadKeys(configuration,
[
    "Portal:Title",
    "Portal:Semester",
    "Portal:SupportEmail",
    "Portal:Admin:Name",
    "Notifications:Sender",
    "Notifications:Channel",
    "FeatureFlags:Registration",
    "Custom:WelcomeMessage"
])));

app.MapGet("/config/section/portal", (IConfiguration configuration) =>
{
    var portalSection = configuration.GetSection("Portal");

    return Results.Ok(new
    {
        Section = portalSection.Path,
        Values = ReadSection(portalSection)
    });
});

app.MapGet("/config/tree", (IConfiguration configuration, string section = "Portal") =>
{
    var selectedSection = configuration.GetSection(section);

    return Results.Ok(new
    {
        Section = selectedSection.Path,
        Tree = BuildTree(selectedSection)
    });
});

app.MapGet("/config/connection", (IConfiguration configuration) => Results.Ok(new
{
    Name = "DefaultConnection",
    Value = configuration.GetConnectionString("DefaultConnection")
}));

app.MapGet("/config/providers", (IConfiguration configuration) =>
{
    var providers = ((IConfigurationRoot)configuration).Providers
        .Select((provider, index) => new
        {
            Order = index + 1,
            Provider = provider.ToString()
        });

    return Results.Ok(new
    {
        Providers = providers
    });
});

app.MapGet("/config/custom", (IConfiguration configuration) => Results.Ok(new
{
    Source = "customsettings.txt",
    Values = ReadKeys(configuration,
    [
        "Custom:WelcomeMessage",
        "Custom:Maintainer",
        "Portal:Semester",
        "FeatureFlags:CustomProviderEnabled"
    ])
}));

app.MapGet("/config/bind", (IConfiguration configuration) =>
{
    var portalOptions = new PortalOptions();
    configuration.GetSection("Portal").Bind(portalOptions);

    return Results.Ok(new
    {
        Method = "IConfiguration.GetSection(\"Portal\").Bind(portalOptions)",
        Portal = portalOptions
    });
});

app.MapGet("/config/options", (
    IOptions<PortalOptions> portalOptions,
    IOptions<NotificationOptions> notificationOptions) => Results.Ok(new
{
    Portal = portalOptions.Value,
    Notifications = notificationOptions.Value
}));

app.MapGet("/config/effective", (IConfiguration configuration, IHostEnvironment environment) =>
{
    var conflictKeys = new[]
    {
        "Portal:Title",
        "Portal:SupportEmail",
        "Portal:Semester",
        "Notifications:Sender"
    };

    return Results.Ok(new
    {
        Environment = environment.EnvironmentName,
        EffectiveValues = conflictKeys.Select(key => new
        {
            Key = key,
            Value = configuration[key],
            WinningProvider = FindWinningProvider(configuration, key),
            ProviderValues = GetProviderValues(configuration, key)
        })
    });
});

app.Run();

static Dictionary<string, string?> ReadKeys(IConfiguration configuration, IEnumerable<string> keys)
{
    return keys.ToDictionary(key => key, key => configuration[key], StringComparer.OrdinalIgnoreCase);
}

static object ReadSection(IConfigurationSection section)
{
    var children = section.GetChildren().ToArray();

    if (children.Length == 0)
    {
        return section.Value ?? string.Empty;
    }

    return children.ToDictionary(child => child.Key, ReadSection, StringComparer.OrdinalIgnoreCase);
}

static object BuildTree(IConfigurationSection section)
{
    return new
    {
        section.Key,
        section.Path,
        section.Value,
        Children = section.GetChildren().Select(BuildTree)
    };
}

static string? FindWinningProvider(IConfiguration configuration, string key)
{
    var root = (IConfigurationRoot)configuration;
    var currentValue = configuration[key];

    foreach (var provider in root.Providers.Reverse())
    {
        if (provider.TryGet(key, out var providerValue) && providerValue == currentValue)
        {
            return provider.ToString();
        }
    }

    return null;
}

static IEnumerable<object> GetProviderValues(IConfiguration configuration, string key)
{
    var root = (IConfigurationRoot)configuration;

    return root.Providers.Select((provider, index) =>
    {
        provider.TryGet(key, out var value);

        return new
        {
            Order = index + 1,
            Provider = provider.ToString(),
            HasValue = value is not null,
            Value = value
        };
    });
}
