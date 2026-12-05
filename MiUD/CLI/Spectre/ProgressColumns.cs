using MiUD.CLI.Spectre;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace MiUD.CLI.ConsoleExtensions;

public sealed class TaskNameColumn : ProgressColumn
{
    /// <inheritdoc/>
    public override IRenderable Render
        (RenderOptions options, ProgressTask task, TimeSpan deltaTime)
    {
        return new Markup(task.GetName())
            .Overflow(Overflow.Ellipsis)
            .Justify(Justify.Right);
    }
}
    
public sealed class TaskStatusColumn : ProgressColumn
{
    /// <inheritdoc/>
    public override IRenderable Render
        (RenderOptions options, ProgressTask task, TimeSpan deltaTime)
    {
        return new Markup(task.GetStatus())
            .Overflow(Overflow.Ellipsis)
            .Justify(Justify.Left);
    }
}
    
public sealed class PagesDownloadedColumn : ProgressColumn
{
    /// <inheritdoc/>
    public override IRenderable Render
        (RenderOptions options, ProgressTask task, TimeSpan deltaTime)
    {
        return task.IsFinished
            ? new Markup($"[green]Сторінок: {                         task.MaxValue}[/]")
            : new Markup( $"[grey]Сторінок: [/]{task.Value}[grey]/[/]{task.MaxValue}");
    }
}