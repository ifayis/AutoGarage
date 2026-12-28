using Microsoft.Extensions.FileProviders;

namespace AutoGarage.Api.Infrastructure;

public static class FrontendHosting
{
    public static void UseAutoGarageFrontend(this WebApplication app, string root)
    {
        if (!File.Exists(Path.Combine(root, "index.html")))
            throw new InvalidOperationException("Frontend build missing. Run Build-AutoGarage.ps1 first.");
        var files = new PhysicalFileProvider(root);
        app.Lifetime.ApplicationStopped.Register(files.Dispose);

        // Only serve public client files. Never turn API errors into a login page.
        app.UseWhen(context =>
        {
            var request = context.Request;
            var path = request.Path;
            return (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
                && context.GetEndpoint() is null
                && !path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
                && !path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase);
        }, branch =>
        {
            branch.Use(async (context, next) =>
            {
                var path = context.Request.Path;
                var relative = path.Value ?? "";
                if (relative.Contains('\\') || relative.Split('/').Any(part => part.StartsWith('.')))
                {
                    context.Response.StatusCode = 404;
                    return;
                }
                if (!Path.HasExtension(relative) && !path.StartsWithSegments("/assets"))
                    context.Request.Path = "/index.html";
                else if (relative != "/index.html" && !PublicExtension(Path.GetExtension(relative)))
                {
                    context.Response.StatusCode = 404;
                    return;
                }
                try { await next(context); }
                finally { context.Request.Path = path; }
            });
            branch.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = files,
                OnPrepareResponse = ctx =>
                {
                    ctx.Context.Response.Headers["Cache-Control"] = "no-cache";
                    ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                }
            });
            branch.Run(context =>
            {
                context.Response.StatusCode = 404;
                return Task.CompletedTask;
            });
        });
    }

    private static bool PublicExtension(string extension) => extension.ToLowerInvariant() is
        ".js" or ".css" or ".svg" or ".png" or ".webp" or ".jpg" or ".jpeg" or ".ico"
        or ".woff" or ".woff2" or ".ttf" or ".gif" or ".avif";
}
