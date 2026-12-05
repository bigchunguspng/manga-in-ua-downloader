using System.CommandLine;

namespace MiUD.CLI.ConsoleExtensions;

public static class Extensions
{
    // HELP BUILDER

    public static IEnumerable<T> RecurseWhileNotNull<T>
        (this T? source, Func<T, T?> next) where T : class
    {
        while (source is not null)
        {
            yield return source;

            source = next(source);
        }
    }

    internal static Argument? Argument
        (this Symbol symbol) => symbol switch
    {
        Option   option   => new Argument<int> { HelpName = option.ArgumentHelpName },
        Command  command  => command.Arguments.FirstOrDefault(),
        Argument argument => argument,
        _                 => throw new NotSupportedException(),
    };
}