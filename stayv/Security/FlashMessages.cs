using System.Text.Json;

namespace stayv.Security;

public static class FlashMessages
{
    public const string CookieName = "stayvia_flash";

    private sealed record FlashPayload(string Type, string Message);

    public static void Set(HttpContext ctx, string type, string message)
    {
        ctx.Items[CookieName] = new FlashPayload(type, message);
        if (ctx.Response.HasStarted) return;

        var json = JsonSerializer.Serialize(new FlashPayload(type, message));
        ctx.Response.Cookies.Append(CookieName, json, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = ctx.Request.IsHttps,
            Path = "/",
            MaxAge = TimeSpan.FromSeconds(60)
        });
    }

    public static bool TryTake(HttpContext? ctx, out string type, out string message)
    {
        type = "";
        message = "";
        if (ctx is null) return false;

        if (ctx.Items.TryGetValue(CookieName, out var itemObj) && itemObj is FlashPayload itemPayload)
        {
            ctx.Items.Remove(CookieName);
            if (!ctx.Response.HasStarted)
                ctx.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });

            type = string.Equals(itemPayload.Type, "error", StringComparison.OrdinalIgnoreCase) ? "error" : "success";
            message = itemPayload.Message;
            return !string.IsNullOrWhiteSpace(message);
        }

        if (!ctx.Request.Cookies.TryGetValue(CookieName, out var raw) || string.IsNullOrWhiteSpace(raw))
            return false;

        if (!ctx.Response.HasStarted)
        {
            ctx.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
        }

        try
        {
            var payload = JsonSerializer.Deserialize<FlashPayload>(raw);
            if (payload is null || string.IsNullOrWhiteSpace(payload.Message))
                return false;

            type = string.Equals(payload.Type, "error", StringComparison.OrdinalIgnoreCase) ? "error" : "success";
            message = payload.Message;
            return true;
        }
        catch
        {
            return false;
        }
    }
}

