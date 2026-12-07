using System.CommandLine.Builder;
using System.CommandLine.Invocation;
using System.Reflection;
using System.Text.Json;
using MiUD.CLI.Spectre;
using MiUD.Tools;
using Spectre.Console;

namespace MiUD.CLI.Console;

public static class Middlewares
{
    // COLOR

    public static CommandLineBuilder UseColorModeSwitch
        (this CommandLineBuilder builder)
    {
        builder.AddMiddleware(async (context, next) =>
        {
            var no_color = context.ParseResult.GetValueForOption(Builder_Root.Op_NoColor);
            if (no_color)
                AnsiConsole.Console.Profile.Capabilities.ColorSystem = ColorSystem.NoColors;

            await next(context);
        }, MiddlewareOrder.ExceptionHandler);

        return builder;
    }

    public static CommandLineBuilder UseDebugModeSwitch
        (this CommandLineBuilder builder)
    {
        builder.AddMiddleware(async (context, next) =>
        {
            Spectre.Extensions.DEBUG_MODE = context.ParseResult.GetValueForOption(Builder_Root.Op_Debug);

            await next(context);
        }, MiddlewareOrder.ExceptionHandler);

        return builder;
    }

    // ERRORS

    public static CommandLineBuilder UseParseErrorReporting
        (this CommandLineBuilder builder)
    {
        builder.AddMiddleware(async (context, next) =>
        {
            if (context.ParseResult.Errors.Count > 0)
                context.InvocationResult = new ParseErrorResult(Builder_Help.Instance);
            else
                await next(context);
        }, MiddlewareOrder.ErrorReporting);

        return builder;
    }

    // VERSION

    private const string
        REPO     = "bigchunguspng/manga-in-ua-downloader",
        RELEASES = "https://" +     "github.com/"       + REPO + "/releases",
        LATEST   = "https://" + "api.github.com/repos/" + REPO + "/releases/latest";

    public static CommandLineBuilder UseVersion
        (this CommandLineBuilder builder, params string[] aliases)
    {
        var versionOption = new VersionOption(aliases);

        builder.Command.AddOption(versionOption);
        builder.AddMiddleware(async (context, next) =>
        {
            if (context.ParseResult.FindResultFor(versionOption) is not null)
            {
                if (context.ParseResult.Errors.Any(e => e.SymbolResult?.Symbol is VersionOption))
                    context.InvocationResult = new ParseErrorResult(Builder_Help.Instance);
                else
                {
                    var current = AssemblyVersion.Value;
                    AnsiConsole.MarkupLine($"\n[yellow]Поточна версія:[/] {current}");
                    try
                    {
                        var latest = await GetLatestVersion();
                        if (latest is null) return;

                        var x = CompareVersions(current.Split('+')[0], latest.tag_name);
                        var hint
                            = x > 0 ? "(новіша)"
                            : x < 0 ? "(старіша)" : "";
                        AnsiConsole.MarkupLine($"[yellow]Остання версія:[/] {latest.tag_name} [dim]{hint}[/]\n");
                        AnsiConsole.MarkupLine("[yellow]Завантажити:[/]");
                        AnsiConsole.MarkupLine($"[deeppink3]{RELEASES}[/]\n");
                    }
                    catch
                    {
                        // YOHOHO!
                    }
                }
            }
            else
                await next(context);
        });

        return builder;
    }

    public static readonly Lazy<string> AssemblyVersion = new(() =>
    {
        var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        var versionAttribute = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        return versionAttribute is null
            ? assembly.GetName().Version?.ToString().TrimEnd('0', '.') ?? "" // 2.5.4.0 -> 2.5.4
            : versionAttribute.InformationalVersion;                         // 2.5.4+f582fa6fe…
    });

    public  record            LatestReleaseInfo(string tag_name);

    private static async Task<LatestReleaseInfo?> GetLatestVersion
        () => await AnsiConsole.Status().StartAsync("...", async ctx =>
    {
        ctx.SetStatus("Отримання інформації...", STATUS_COLOR);
        var client = new HttpClient();
        client.DefaultRequestHeaders.Add("User-Agent", "request");
        var response = await client.GetAsync(LATEST);
        var content = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize(content, Json.Default.LatestReleaseInfo);
    });

    private static int CompareVersions(string current, string latest)
    {
        var parts1 = current.Split('.');
        var parts2 = latest .Split('.');

        var maxLength = Math.Max(parts1.Length, parts2.Length);

        for (var i = 0; i < maxLength; i++)
        {
            var vC = i < parts1.Length ? int.Parse(parts1[i]) : 0;
            var vL = i < parts2.Length ? int.Parse(parts2[i]) : 0;

            if (vC > vL) return -1;
            if (vC < vL) return 1;
        }

        return 0;
    }
}