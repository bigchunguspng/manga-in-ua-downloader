using System.CommandLine;
using System.CommandLine.Help;
using MiUD.Tools;
using Spectre.Console;

namespace MiUD.CLI.Console;

public class Builder_Help(LocalizationResources localization)
    :    HelpBuilder     (localization, ConsoleHelpers.GetTerminalWidth())
{
    private static readonly Padding      Indent   = new(2, 0, 0, 0);
    public  static readonly Builder_Help Instance = new(Localization.Instance);

    public void HideDefaultValue(Option option)
    {
        this.CustomizeSymbol(option, secondColumnText: option.Description);
    }

    public override void Write(HelpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Command.IsHidden) return;

        foreach (var writeSection in GetLayout())
        {
            writeSection(context);
            AnsiConsole.WriteLine();
        }
    }

    /// Gets the default sections to be written for command line help.
    private IEnumerable<HelpSectionDelegate> GetLayout()
    {
        yield return GetSection_EpicLogo();
        yield return GetSection_Synopsis();
        yield return GetSection_CommandUsage();
        yield return GetSection_CommandArguments();
        yield return GetSection_Options();
    }

    // SECTIONS

    private bool ShowLogo => MaxWidth >= 40;

    private HelpSectionDelegate GetSection_EpicLogo() => _ =>
    {
        if (!ShowLogo) return;

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("  [blue] ███╗   ███╗ ██╗[/] [yellow]██╗   ██╗[/] ██████╗ ");
        AnsiConsole.MarkupLine("  [blue] ████╗ ████║ ╚═╝[/] [yellow]██║   ██║[/] ██╔══██╗");
        AnsiConsole.MarkupLine("  [blue] ██╔████╔██║ ██╗[/] [yellow]██║   ██║[/] ██║  ██║");
        AnsiConsole.MarkupLine("  [blue] ██║╚██╔╝██║ ██║[/] [yellow]██║   ██║[/] ██║  ██║");
        AnsiConsole.MarkupLine("  [blue] ██║ ╚═╝ ██║ ██║[/] [yellow]╚██████╔╝[/] ██████╔╝");
        AnsiConsole.Markup    ("  [blue] ╚═╝     ╚═╝ ╚═╝[/] [yellow] ╚═════╝ [/] ╚═════╝ ");

        if (MaxWidth >= 48)
        {
            var version = Middlewares.AssemblyVersion.Value.Split('+')[0];
            if (version.IsNotNull_NorWhiteSpace())
                AnsiConsole.Markup($"v{version}");
        }
    };

    /// Writes a help section describing a command's synopsis.
    private HelpSectionDelegate GetSection_Synopsis() => ctx =>
    {
        WriteHeading(ShowLogo ? "" : null, ctx.Command.Description);
    };

    /// Writes a help section describing a command's usage.
    private HelpSectionDelegate GetSection_CommandUsage() => ctx =>
    {
        var usage = string.Join(" ", GetUsageParts(ctx.Command).Where(x => x.IsNotNull_NorWhiteSpace()));

        WriteHeading(ctx.HelpBuilder.LocalizationResources.HelpUsageTitle(), usage);

        IEnumerable<string> GetUsageParts(Command command)
        {
            var displayOptionTitle = false;

            var parentCommands = command
                .RecurseWhileNotNull(c => c.Parents.OfType<Command>().FirstOrDefault())
                .Reverse();

            foreach (var parentCommand in parentCommands)
            {
                if (displayOptionTitle == false)
                    displayOptionTitle = parentCommand.Options.Any(IsGlobalAndNotHidden);

                yield return parentCommand.Name;
                yield return FormatArgumentUsage(parentCommand.Arguments);
            }

            var hasCommandWithHelp = command.Subcommands.Any(x => !x.IsHidden);
            if (hasCommandWithHelp)
            {
                yield return LocalizationResources.HelpUsageCommand();
            }

            _ = displayOptionTitle = displayOptionTitle || command.Options.Any(x => !x.IsHidden);
            if (displayOptionTitle)
            {
                yield return LocalizationResources.HelpUsageOptions();
            }

            if (!command.TreatUnmatchedTokensAsErrors)
            {
                yield return LocalizationResources.HelpUsageAdditionalArguments();
            }
        }
    };

    /// Writes a help section describing a command's arguments.
    private HelpSectionDelegate GetSection_CommandArguments() => ctx =>
    {
        var commandArguments = GetCommandArgumentRows(ctx.Command, ctx).ToArray();
        if (commandArguments.Length <= 0) return;

        WriteHeading(ctx.HelpBuilder.LocalizationResources.HelpArgumentsTitle());
        WriteColumns(commandArguments);

        IEnumerable<TwoColumnHelpRow> GetCommandArgumentRows(Command command, HelpContext context) => command
            .RecurseWhileNotNull(c => c.Parents.OfType<Command>().FirstOrDefault())
            .Reverse()
            .SelectMany(cmd => cmd.Arguments.Where(a => !a.IsHidden))
            .Select(a => GetTwoColumnRow(a, context))
            .Distinct();
    };

    /// Writes a help section describing a command's options.
    private HelpSectionDelegate GetSection_Options() => ctx =>
    {
        // by making this logic more complex, we were able to get some nice perf wins elsewhere
        List<TwoColumnHelpRow> options = [];
        HashSet<Option>  uniqueOptions = [];
        foreach (var option in ctx.Command.Options)
        {
            if (!option.IsHidden && uniqueOptions.Add(option))
            {
                options.Add(GetTwoColumnRow(option, ctx));
            }
        }

        var    current = ctx.Command;
        while (current is not null)
        {
            Command? parentCommand = null;
            var    parent = new ParentNode(current.Parents.FirstOrDefault());
            while (parent is not null)
            {
                if ((parentCommand = parent.Symbol as Command) is not null)
                {
                    foreach (var option in parentCommand.Options)
                    {
                        // global help aliases may be duplicated, we just ignore them
                        if (IsGlobalAndNotHidden(option) && uniqueOptions.Add(option))
                        {
                            options.Add(GetTwoColumnRow(option, ctx));
                        }
                    }

                    break;
                }

                parent = parent.Next;
            }

            current = parentCommand;
        }

        if (options.Count <= 0) return;

        WriteHeading(ctx.HelpBuilder.LocalizationResources.HelpOptionsTitle());
        WriteColumns(options);
        AnsiConsole.WriteLine();
    };

    /// Writes a help section describing a command's subcommands.
    /*private HelpSectionDelegate GetSection_Subcommands() => ctx =>
    {
        var subcommands = ctx.Command.Subcommands.Where(x => !x.IsHidden).Select(x => GetTwoColumnRow(x, ctx)).ToArray();
        if (subcommands.Length <= 0) return;

        WriteHeading(LocalizationResources.HelpCommandsTitle());
        WriteColumns(subcommands);
    };*/

    // SUPPORTING

    private static void WriteHeading(string? heading, string? description = null)
    {
        if (heading != null)
        {
            AnsiConsole.MarkupLine(heading);
        }

        if (description.IsNotNull_NorWhiteSpace())
        {
            AnsiConsole.Write(new Padder(new Markup(description), Indent));
        }
    }

    private static void WriteColumns(IReadOnlyList<TwoColumnHelpRow> items)
    {
        if (items.Count == 0) return;

        var table = new Table()
            .Border(TableBorder.None)
            .HideHeaders()
            .AddColumn(new TableColumn(string.Empty))
            .AddColumn(new TableColumn(string.Empty));

        foreach (var row in items)
        {
            table.AddRow(new Markup(row.FirstColumnText), new Markup(row.SecondColumnText));
        }

        AnsiConsole.Write(new Padder(table, Indent));
    }

    private new TwoColumnHelpRow GetTwoColumnRow(Symbol symbol, HelpContext context)
    {
        ArgumentNullException.ThrowIfNull(symbol);

        if (symbol is IdentifierSymbol option) // or command
            return GetOptionRow();

        if (symbol is Argument argument)
            return GetArgumentRow();

        throw new NotSupportedException($"Symbol type {symbol.GetType()} is not supported.");

        TwoColumnHelpRow GetOptionRow()
        {
            var column1 =         GetIdentifierSymbolUsageLabel (option, context);
            var column2 = Default.GetIdentifierSymbolDescription(option);

            return new TwoColumnHelpRow(column1, column2);
        }

        TwoColumnHelpRow GetArgumentRow()
        {
            var column1 =         GetArgumentUsageLabel (argument);
            var column2 = Default.GetArgumentDescription(argument);

            return new TwoColumnHelpRow(column1, column2);
        }
    }

    private string GetIdentifierSymbolUsageLabel(IdentifierSymbol symbol, HelpContext context)
    {
        var tight = MaxWidth <= 64;

        var aliases = symbol is Option
            ? symbol.Aliases
                .Where  (a => symbol is not Option || a.StartsWith('-'))
                .OrderBy(a => a.Length)
                .ThenBy (a => a, StringComparer.OrdinalIgnoreCase)
                .Select (a => a.PadRight(3))
                .ToList()
            : symbol.Aliases.ToList(); // I hope it'll work when I add search comma...

        for (var i = 1; i < aliases.Count; i++)
        {
            aliases[i] = $"[dim]{aliases[i]}[/]";
        }

        var argument = symbol.Argument();
        if (argument is { IsHidden: false })
        {
            var argument_label = GetArgumentUsageLabel(argument, optional: true);
            if (argument_label.IsNotNull_NorWhiteSpace())
            {
                aliases[tight ? 0 : ^1] += $" {argument_label}";
            }
        }

        var column1 = string.Join(tight ? "\n" : "  ", aliases);

        if (symbol is Option { IsRequired: true }) // not in use currently
        {
            column1 += $" {context.HelpBuilder.LocalizationResources.HelpOptionsRequiredLabel()}";
        }

        return column1;
    }

    private static string GetArgumentUsageLabel(Argument argument, bool optional = false)
    {
        var empty = argument.HelpName.IsNull_OrWhiteSpace();
        if (empty && optional) return string.Empty;
        return $"[orange3][[{(empty ? argument.Name : argument.HelpName)}]][/]";
    }

    private static string FormatArgumentUsage(IReadOnlyList<Argument> arguments)
    {
        return $"[orange3][[{string.Join("]] [[", arguments.Select(a => a.Name))}]][/]";
    }

    private static bool IsGlobalAndNotHidden(Option x)
    {
        return false;
        // return (bool)(x.GetType().GetProperty("IsGlobal")?.GetValue(x) ?? false) && !x.IsHidden;
        // none of options are global in this app.
    }
}

internal sealed class ParentNode
{
    internal ParentNode(Symbol? symbol) => Symbol = symbol;

    internal Symbol? Symbol { get; }

    internal ParentNode? Next { get; set; }
}