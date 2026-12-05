using System.Diagnostics.CodeAnalysis;

namespace MiUD.Tools;

public static class Extensions
{
    // STRING

    public static bool IsNull_OrWhiteSpace
        ([NotNullWhen(false)] this string? text) => string.IsNullOrWhiteSpace(text);

    public static bool IsNotNull_NorWhiteSpace
        ([NotNullWhen(true )] this string? text) => string.IsNullOrWhiteSpace(text) == false;

    public static string? MakeNull_IfWhiteSpace
        (this string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
}