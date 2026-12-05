using System.CommandLine.Invocation;
using MiUD.CLI.MangaRequestHandlers;
using Spectre.Console;

namespace MiUD.CLI.Commands;

public class RootCommandHandler(List<IMangaRequestHandler> MangaHandlers) : ICommandHandler
{
    public int Invoke(InvocationContext context)
    {
        return InvokeAsync(context).Result;
    }

    public async Task<int> InvokeAsync(InvocationContext context)
    {
        var result = context.ParseResult;
        var url         = result.GetValueForArgument(RootCommandBuilder.Arg_URL).ToString();
        var search_mode = result.GetValueForOption(RootCommandBuilder.Op_Search);
        if (search_mode)
        {
            return await MangaHandlers.First().SearchAsync(context);
        }

        var handler = MangaHandlers.FirstOrDefault(x => x.CanHandleThis(url));
        if (handler != null)
        {
            return await handler.InvokeAsync(context);
        }

        AnsiConsole.MarkupLine("\nПеревірте [fuchsia]URL[/]. Поточна версія програми підтримує лише наступні ресурси:\n");
        AnsiConsole.MarkupLine(string.Join('\n', MangaHandlers.Select(x => $" - [deeppink3]{x.Supported_URL}[/]")));
        AnsiConsole.WriteLine();

        return -1;
    }
}