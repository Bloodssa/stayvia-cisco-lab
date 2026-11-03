using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using stayv.Components;
using stayv.Data;
using stayv.Repositories;
using stayv.Services;
using System.Security.Claims;

// Maps full_name (database) to FullName (C#) automatically.
DefaultTypeMap.MatchNamesWithUnderscores = true;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

builder.Services.AddSingleton<DbConnectionFactory>();
builder.Services.AddScoped<UserRepository>();
builder.Services.AddScoped<AuthService>();

var auth = builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, o =>
    {
        o.LoginPath = "/login";
        o.ExpireTimeSpan = TimeSpan.FromDays(14);
        o.SlidingExpiration = true;
    })
    .AddCookie("External");

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
var googleEnabled = !string.IsNullOrWhiteSpace(googleClientId)
                    && !string.IsNullOrWhiteSpace(googleClientSecret);


builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();


app.MapGet("/auth/google/complete", async (HttpContext ctx, AuthService authService) =>
{
    var result = await ctx.AuthenticateAsync("External");
    if (!result.Succeeded || result.Principal is null)
        return Results.Redirect("/login?error=google");

    var googleId = result.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
    var email = result.Principal.FindFirstValue(ClaimTypes.Email);
    var name = result.Principal.FindFirstValue(ClaimTypes.Name) ?? "";

    if (googleId is null || email is null)
        return Results.Redirect("/login?error=google");

    var user = await authService.FindOrCreateGoogleUserAsync(googleId, email, name);

    await ctx.SignOutAsync("External");
    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        AuthService.CreatePrincipal(user));

    return Results.Redirect("/");
});

app.MapPost("/auth/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
}).DisableAntiforgery();

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();