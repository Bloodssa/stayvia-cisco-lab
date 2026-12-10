using db1.Entities.Dto;
using db1.Helpers;
using db1.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using QuestPDF.Infrastructure;
using stayv.Components;
using stayv.Extensions;
using stayv.Security;
using stayv.Services;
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

// QuestPDF community license (must be set before any PDF is generated)
QuestPDF.Settings.License = LicenseType.Community;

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

app.MapGet("/auth/google", (string? returnUrl) =>
{
    if (!googleEnabled) return Results.Redirect("/login?error=google");

    var props = new AuthenticationProperties { RedirectUri = "/auth/google/callback" };
    if (AuthClaims.IsSafeLocalUrl(returnUrl))
        props.Items["returnUrl"] = returnUrl!;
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
    string? returnUrl = null;
    if (external.Properties?.Items.TryGetValue("returnUrl", out var rawReturn) == true
        && AuthClaims.IsSafeLocalUrl(rawReturn))
    {
        returnUrl = rawReturn;
    }

    await ctx.SignOutAsync("External");   // throw away the temporary cookie

    if (googleId is null || email is null)
        return Results.Redirect("/login?error=google");

    var result = await auth.LoginWithGoogleAsync(new GoogleLoginRequest(googleId, email, name!));
    if (!result.Success)
    {
        // Staff email detected — special error code shown on /login
        if (result.Error == "STAFF_EMAIL")
            return Results.Redirect("/login?error=google-staff");
        return Results.Redirect("/login?error=google");
    }

    var user = result.Value!;
    await ctx.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        AuthClaims.CreatePrincipal(user));

    var destination = returnUrl ?? AuthClaims.HomeFor(user);

    // Redirect to complete-profile if missing contact/address
    if (string.IsNullOrWhiteSpace(user.ContactNumber) || Stayvia.Core.Helpers.AddressHelper.IsEmpty(user.Address))
    {
        return Results.Redirect($"/account/complete-profile?returnUrl={Uri.EscapeDataString(destination)}");
    }

    return Results.Redirect(destination);
});

app.MapGet("/auth/google/link", (HttpContext ctx) =>
{
    var profileUrl = AuthClaims.ProfileUrlFor(ctx.User);
    if (!googleEnabled)
    {
        FlashMessages.Set(ctx, "error", "Google sign-in isn't available right now.");
        return Results.Redirect(profileUrl);
    }

    var props = new AuthenticationProperties { RedirectUri = "/auth/google/link/callback" };
    return Results.Challenge(props, new[] { GoogleDefaults.AuthenticationScheme });
}).RequireAuthorization();

app.MapGet("/auth/google/link/callback", async (HttpContext ctx, IAccountService accountSvc) =>
{
    if (ctx.User.Identity?.IsAuthenticated != true)
        return Results.Redirect("/login");

    var profileUrl = AuthClaims.ProfileUrlFor(ctx.User);
    var external = await ctx.AuthenticateAsync("External");
    await ctx.SignOutAsync("External");

    if (!external.Succeeded || external.Principal is null)
    {
        FlashMessages.Set(ctx, "error", "Google did not return your account details.");
        return Results.Redirect(profileUrl);
    }

    var googleId = external.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
    var email = external.Principal.FindFirstValue(ClaimTypes.Email);

    if (string.IsNullOrWhiteSpace(googleId) || string.IsNullOrWhiteSpace(email))
    {
        FlashMessages.Set(ctx, "error", "Google did not return your account details.");
        return Results.Redirect(profileUrl);
    }

    var result = await accountSvc.LinkGoogleAsync(new LinkGoogleRequest(googleId, email));
    if (!result.Success)
    {
        FlashMessages.Set(ctx, "error", result.Error ?? "Could not connect your Google account.");
        return Results.Redirect(profileUrl);
    }

    FlashMessages.Set(ctx, "success", "Google account connected.");
    return Results.Redirect(profileUrl);
}).RequireAuthorization();

// ─── Report download endpoints ──────────────────────────────────────────────
// GET endpoints — no antiforgery needed, auth enforced via RequireAuthorization.
// ICurrentUser is Scoped/Blazor-only; we check the cookie claim directly here.

static bool IsAdmin(HttpContext ctx)
    => ctx.User.IsInRole("Admin");

// 1. Revenue
app.MapGet("/admin/reports/revenue/download", async (
    string? from, string? to, string? format,
    ReportExportService svc, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Forbid();
    DateOnly? f = DateOnly.TryParse(from, out var fd) ? fd : null;
    DateOnly? t = DateOnly.TryParse(to, out var td) ? td : null;

    if (format == "csv")
    {
        var bytes = await svc.RevenueAsCsvAsync(f, t);
        return Results.File(bytes, "text/csv", "revenue.csv");
    }
    else
    {
        var bytes = await svc.RevenueAsPdfAsync(f, t);
        return Results.File(bytes, "application/pdf", "revenue.pdf");
    }
}).RequireAuthorization();

// 2. Occupancy
app.MapGet("/admin/reports/occupancy/download", async (
    string? date, string? format,
    ReportExportService svc, HttpContext ctx, TimeProvider clock) =>
{
    if (!IsAdmin(ctx)) return Results.Forbid();
    DateOnly d = DateOnly.TryParse(date, out var pd) ? pd : HotelTime.Today(clock);

    if (format == "csv")
    {
        var bytes = await svc.OccupancyAsCsvAsync(d);
        return Results.File(bytes, "text/csv", $"occupancy-{d:yyyy-MM-dd}.csv");
    }
    else
    {
        var bytes = await svc.OccupancyAsPdfAsync(d);
        return Results.File(bytes, "application/pdf", $"occupancy-{d:yyyy-MM-dd}.pdf");
    }
}).RequireAuthorization();

// 3. Upcoming
app.MapGet("/admin/reports/upcoming/download", async (
    string? from, string? to, string? format,
    ReportExportService svc, HttpContext ctx, TimeProvider clock) =>
{
    if (!IsAdmin(ctx)) return Results.Forbid();
    DateOnly today = HotelTime.Today(clock);
    DateOnly f = DateOnly.TryParse(from, out var fd) ? fd : today;
    DateOnly t = DateOnly.TryParse(to, out var td) ? td : today.AddDays(7);

    if (format == "csv")
    {
        var bytes = await svc.UpcomingAsCsvAsync(f, t);
        return Results.File(bytes, "text/csv", "upcoming.csv");
    }
    else
    {
        var bytes = await svc.UpcomingAsPdfAsync(f, t);
        return Results.File(bytes, "application/pdf", "upcoming.pdf");
    }
}).RequireAuthorization();

// 4. Billing
app.MapGet("/admin/reports/billing/download", async (
    long? reservationId, long? guestId, string? period, string? format,
    ReportExportService svc, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Forbid();
    long resId = reservationId ?? 0;
    long gId = guestId ?? 0;
    string p = string.IsNullOrWhiteSpace(period) ? "1y" : period;
    string slug = resId > 0 ? $"billing-{resId}" : $"billing-{(gId > 0 ? $"guest-{gId}" : "all")}-{p}";

    if (format == "csv")
    {
        var bytes = await svc.BillingAsCsvAsync(resId, gId, p);
        return Results.File(bytes, "text/csv", $"{slug}.csv");
    }
    else
    {
        var bytes = await svc.BillingAsPdfAsync(resId, gId, p);
        return Results.File(bytes, "application/pdf", $"{slug}.pdf");
    }
}).RequireAuthorization();

// 5. Guest history
app.MapGet("/admin/reports/guest-history/download", async (
    long? guestId, string? period, string? format,
    ReportExportService svc, HttpContext ctx) =>
{
    if (!IsAdmin(ctx)) return Results.Forbid();
    long id = guestId ?? 0;
    string p = string.IsNullOrWhiteSpace(period) ? "1y" : period;
    string slug = id > 0 ? $"guest-history-{id}-{p}" : $"guest-history-all-{p}";

    if (format == "csv")
    {
        var bytes = await svc.GuestHistoryAsCsvAsync(id, p);
        return Results.File(bytes, "text/csv", $"{slug}.csv");
    }
    else
    {
        var bytes = await svc.GuestHistoryAsPdfAsync(id, p);
        return Results.File(bytes, "application/pdf", $"{slug}.pdf");
    }
}).RequireAuthorization();

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();

public partial class Program { }