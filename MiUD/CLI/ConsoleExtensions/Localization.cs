using System.CommandLine;
using System.CommandLine.Parsing;
using Spectre.Console;

namespace MiUD.CLI.ConsoleExtensions;

public class Localization : LocalizationResources
{
    /// Gets a global instance of the <see cref="Localization"/> class.
    public new static Localization Instance { get; } = new();

    public override string           HelpUsageTitle () => "[gold1]Використання:[/]";
    public override string       HelpArgumentsTitle () => "[gold1]Аргументи:[/]";
    public override string         HelpOptionsTitle () => "[gold1]Опції:[/]";
    public override string        HelpCommandsTitle () => "[gold1]Команди:[/]";

    public override string         HelpUsageOptions () => Markup.Escape("[опції]");

    public override string VersionOptionDescription () => "Версія програми.";
    public override string    HelpOptionDescription () => "Довідка.";

    public override string RequiredArgumentMissing
        (SymbolResult symbolResult)
        => $"""Команда "{symbolResult.Symbol.Name}" була викликана без необхідного аргументу.""";

    public override string ArgumentConversionCannotParseForOption
        (string value, string option, Type expected)
        => $"""Не вдалося розібрати аргумент "{value}" до опції "{option}" як значення типу "{expected}".""";

    public override string UnrecognizedCommandOrArgument
        (string arg)
        => $"""Не вдалося розпізнати аргумент або команду "{arg}".""";

    public override string SuggestionsTokenNotMatched
        (string token)
        => $"""Не вдалося розпізнати "{token}". Можливо ви мали на увазі щось із цього?""";

    public override string VersionOptionCannotBeCombinedWithOtherArguments
        (string option)
        => $"""Опцію "{option}" не можна поєднувати з іншими аргументами.""";
}