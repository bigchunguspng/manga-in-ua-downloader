using System.CommandLine.Invocation;
using MiUD.CLI.Console;
using Spectre.Console;

namespace MiUD.CLI.Commands;

public interface IMangaResourceHandler : ICommandHandler
{
    string    MainPage_URL { get; }
    bool      CanHandle    (string url);
    Task<int> SearchAsync  (InvocationContext context);
}

public class Handler_Root(List<IMangaResourceHandler> MangaHandlers) : ICommandHandler
{
    public int Invoke(InvocationContext context)
    {
        return InvokeAsync(context).Result;
    }

    public async Task<int> InvokeAsync(InvocationContext context)
    {
        var result = context.ParseResult;
        var url         = result.GetValueForArgument(Builder_Root.Arg_URL);
        var search_mode = result.GetValueForOption  (Builder_Root.Op_Search);
        if (search_mode)
        {
            return await MangaHandlers.First().SearchAsync(context);
        }

        var handler =    MangaHandlers.FirstOrDefault(x => x.CanHandle(url));
        if (handler != null)
        {
            return await handler.InvokeAsync(context);
        }

        AnsiConsole.MarkupLine("\nПеревірте [fuchsia]URL[/]. Поточна версія програми підтримує лише наступні ресурси:\n");
        AnsiConsole.MarkupLine(string.Join('\n', MangaHandlers.Select(x => $" - [deeppink3]{x.MainPage_URL}[/]")));
        AnsiConsole.WriteLine();

        return -1;
    }
}