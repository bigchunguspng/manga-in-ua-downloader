using System.CommandLine;

namespace MiUD.CLI.Console;

public class VersionOption(string[] aliases)
    :               Option<bool>   (aliases)
{
    public override string Description
        => Localization.Instance.VersionOptionDescription();

    public override bool Equals
        (object? obj) => obj is VersionOption;

    public override int GetHashCode
        () => typeof(VersionOption).GetHashCode();
}