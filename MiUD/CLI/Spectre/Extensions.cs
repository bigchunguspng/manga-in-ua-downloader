using System.Text.RegularExpressions;
using Spectre.Console;

namespace MiUD.CLI.Spectre;

public static class Extensions
{
    // ...

    public static bool DEBUG_MODE =
#if DEBUG
        true;
#else
        false;
#endif

    public static string ReadableText
        (this Exception e)
    {
        var name    =              e.GetType().Name.EscapeMarkup();
        var message =              e.Message       .EscapeMarkup();
        var stack   = DEBUG_MODE ? e.StackTrace    .EscapeMarkup() : null;
        if (stack  != null)
        {
            try
            {
                stack = stack.Replace("\r\n--- End of stack trace from previous location ---", "");
                stack = stack.Replace(  "\n--- End of stack trace from previous location ---", "");
                stack = _r_trace.Replace(stack, match => // ^ AOT spams with this every other line
                {
                    var c = match.Groups[1].Value;
                    var m = match.Groups[2].Value;
                    var p = match.Groups[3].Value;
                    var f = match.Groups[4].Value;
                    var l = match.Groups[5].Value;
                    var part1 = $"at [/][violet]{c}[/].[lime]{m}[/]{p}[dim]";
                    var part2 = l == "" ? "" : $" in[/] [yellow]{f}[/][dim]:line[/] [blue]{l}[/][dim]";
                    return $"{part1}{part2}";
                });
            }
            catch
            {
                //
            }
        }
        return $"\n[white]{name}:[/] [red]{message}[/]\n[dim]{stack}[/]\n";
    }

    private static readonly Regex
        _r_trace = new(@"at (MiUD[^ ]+)\.([^ ()]+)(\([^)]*\))(?: in (.+):line (\d+))?");

    // STATUS

    public static void SetStatus
        (this StatusContext context, string status, string color = "default")
        => context.Status = $"[{color}]{status}[/]";

    // PROGRESS TASK

    public static string GetStatus
        (this ProgressTask task)
        => task.HasStatus()
            ? task.Description.Substring(task.GetStatusIndex() + 1)
            : string.Empty;

    public static string GetName
        (this ProgressTask task)
        => task.HasStatus()
            ? task.Description.Remove(task.GetStatusIndex())
            : task.Description;

    public static void SetStatus
        (this ProgressTask task, string? status)
        => task.Description = status != null
            ? $"{task.GetName()}\t{status}"
            :    task.GetName();

    private static bool HasStatus
        (this ProgressTask task)
        => task.GetStatusIndex() >= 0;

    private static int GetStatusIndex
        (this ProgressTask task)
        => task.Description.IndexOf('\t');
}