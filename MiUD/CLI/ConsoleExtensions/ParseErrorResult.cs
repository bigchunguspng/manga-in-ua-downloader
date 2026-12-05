using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.CommandLine.IO;
using Spectre.Console;

namespace MiUD.CLI.ConsoleExtensions;

public class ParseErrorResult(HelpBuilder help) : IInvocationResult
{
    /// <inheritdoc />
    public void Apply(InvocationContext context)
    {
        var result = context.ParseResult;
        if (result.Tokens.Count == 0) // 0 args >> show help
        {
            var helpContext = new HelpContext
            (
                help,
                result.CommandResult.Command,
                context.Console.Out.CreateTextWriter(),
                result
            );

            help.Write(helpContext);

            context.ExitCode = 0;
        }
        else // tell about error(s)
        {
            foreach (var error in result.Errors)
            {
                AnsiConsole.MarkupLine($"[red]{error.Message.EscapeMarkup()}[/]");
            }

            AnsiConsole.MarkupLine("\nВикористайте опцію [yellow]-?[/] / [yellow]--help[/] для перегляду довідки.\n");

            context.ExitCode = 1;
        }
    }
}