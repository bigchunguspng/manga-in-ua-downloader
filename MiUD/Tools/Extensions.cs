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

    public static string RemoveIllegalChars
        (this string path)
    {
        var chars = Path.GetInvalidFileNameChars();
        return string.Join("", path.Split(chars));
    }

    public static string CenterEllipsis
        (this string text, int length)
    {
        var extra =  text.Length - length + 1;
        var i     = (text.Length - extra) / 2;
        return string.Concat(text.AsSpan(0, i), "…", text.AsSpan(i + extra));
    }

    // PARSING

    public static float ParseF32
        (this string text, float fallback)
        => float.TryParse(text.Replace(',', '.'), out var f32) ? f32 : fallback;

    // HTTP

    public static async Task<string> ReadContent
        (this Task<HttpResponseMessage> request)
    {
        var response = await request;
        _ = response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}