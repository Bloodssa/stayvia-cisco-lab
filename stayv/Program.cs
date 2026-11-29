using db1.Entities.Dto;
using db1.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using stayv.Components;
using stayv.Extensions;
using stayv.Security;
using stayv.UiMock;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 55 * 1024 * 1024;
});

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 55 * 1024 * 1024;
});

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// Core connection factory, hasher, repositories, services and ICurrentUser
builder.Services.AddStayviaServices(builder.Configuration);
builder.Services.AddSingleton<MockStore>();

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
var googleEnabled = !string.IsNullOrWhiteSpace(googleClientId)
                    && !string.IsNullOrWhiteSpace(googleClientSecret);

var authBuilder = builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, o =>
    {
        o.LoginPath = "/login";
        o.AccessDeniedPath = "/access-denied";
        o.ExpireTimeSpan = TimeSpan.FromDays(14);
        o.SlidingExpiration = true;
        o.AccessDeniedPath = "/";
    })
    .AddCookie("External");

if (googleEnabled)
{
    authBuilder.AddGoogle(GoogleDefaults.AuthenticationScheme, o =>
    {
        o.ClientId = googleClientId!;
        o.ClientSecret = googleClientSecret!;
        o.SignInScheme = "External";   // Google result goes into the temporary cookie
    });
}

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

app.UseStaticFiles();

// Serve the shared room photos at /room-images/{file}
var imageFolder = builder.Configuration["RoomImages:Folder"]
    ?? throw new InvalidOperationException("Missing RoomImages:Folder in appsettings.json.");
Directory.CreateDirectory(imageFolder);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(imageFolder),
    RequestPath = "/room-images"
});

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapPost("/auth/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
}).DisableAntiforgery();

app.MapGet("/auth/google", () =>
{
    if (!googleEnabled) return Results.Redirect("/login?error=google");

    var props = new AuthenticationProperties { RedirectUri = "/auth/google/callback" };
    return Results.Challenge(props, new[] { GoogleDefaults.AuthenticationScheme });
});

app.MapGet("/auth/google/callback", async (HttpContext ctx, IAuthService auth) =>
{
    var external = await ctx.AuthenticateAsync("External");
    if (!external.Succeeded || external.Principal is null)
        return Results.Redirect("/login?error=google");

    var googleId = external.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
    var email = external.Principal.FindFirstValue(ClaimTypes.Email);
    var name = external.Principal.FindFirstValue(ClaimTypes.Name) ?? email;

    await ctx.SignOutAsync("External");   // throw away the temporary cookie

    if (googleId is null || email is null)
        return Results.Redirect("/login?error=google");

    var result = await auth.LoginWithGoogleAsync(new GoogleLoginRequest(googleId, email, name!));
    if (!result.Success)
        return Results.Redirect("/login?error=google");

    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        AuthClaims.CreatePrincipal(result.Value!));

    return Results.Redirect(AuthClaims.HomeFor(result.Value!));
});

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();