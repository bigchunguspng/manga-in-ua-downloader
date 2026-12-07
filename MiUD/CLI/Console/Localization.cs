using System.CommandLine;
using System.CommandLine.Parsing;
using Spectre.Console;

namespace MiUD.CLI.Console;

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
    {
        var symbol = symbolResult.Symbol;
        var thing  = symbol is Option ? "Опція" : "Команда";
        var name   = symbol is Option opt ? string.Join(" / ", opt.Aliases) : symbol.Name;
        return $"""{thing} "{name}" була викликана без необхідного аргументу.""";
    }

    public override string ArgumentConversionCannotParseForOption
        (string value, string option, Type expected)
    {
        var type = expected.Name switch
        {
            "Single" => "дробове число",
            "Int32"  => "ціле число",
            _ => expected.Name,
        };
        return $"""Не вдалося розібрати аргумент "{value}" до опції "{option}" як значення типу "{type}".""";
    }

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