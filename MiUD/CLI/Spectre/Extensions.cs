using Spectre.Console;

namespace MiUD.CLI.Spectre;

public static class Extensions
{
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