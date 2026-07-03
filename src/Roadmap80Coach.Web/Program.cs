using Microsoft.AspNetCore.Hosting.StaticWebAssets;
using Microsoft.Extensions.FileProviders;
using Roadmap80Coach.Web;

var builder = WebApplication.CreateBuilder(args);
StaticWebAssetsLoader.UseStaticWebAssets(builder.Environment, builder.Configuration);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient("CoachApi", client =>
{
    var apiBaseUrl = builder.Configuration["CoachApi:BaseUrl"] ?? "http://localhost:5000";
    client.BaseAddress = new Uri(apiBaseUrl);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAntiforgery();
app.UseStaticFiles();
UseBlazorFrameworkAssetFallback(app);

app.MapStaticAssets();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static void UseBlazorFrameworkAssetFallback(WebApplication app)
{
    var packageRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".nuget",
        "packages",
        "microsoft.aspnetcore.app.internal.assets");
    if (!Directory.Exists(packageRoot))
    {
        return;
    }

    var frameworkRoot = Directory
        .GetDirectories(packageRoot)
        .OrderByDescending(Path.GetFileName)
        .Select(path => Path.Combine(path, "_framework"))
        .FirstOrDefault(Directory.Exists);
    if (frameworkRoot is null)
    {
        return;
    }

    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(frameworkRoot),
        RequestPath = "/_framework"
    });
}
