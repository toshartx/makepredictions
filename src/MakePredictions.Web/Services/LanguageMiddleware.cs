using System.Globalization;

namespace MakePredictions.Web.Services;

public sealed class LanguageMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var language = context.Request.Cookies["lang"];
        if (language is not ("ru" or "en"))
        {
            var accept = context.Request.Headers.AcceptLanguage.ToString();
            language = accept.Contains("en", StringComparison.OrdinalIgnoreCase) ? "en" : "ru";
            if (!context.Request.Path.StartsWithSegments("/_blazor") &&
                !context.Request.Path.StartsWithSegments("/_framework"))
            {
                context.Response.Cookies.Append("lang", language, new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    HttpOnly = false,
                    SameSite = SameSiteMode.Lax,
                    Secure = context.Request.IsHttps,
                    IsEssential = true
                });
            }
        }

        var culture = CultureInfo.GetCultureInfo(language == "en" ? "en-US" : "ru-RU");
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;

        context.Response.Headers["Content-Language"] = language;
        await next(context);
    }
}
