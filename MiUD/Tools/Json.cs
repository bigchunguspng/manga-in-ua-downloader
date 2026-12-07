using System.Text.Json;
using System.Text.Json.Serialization;
using MiUD.CLI.Console;
using MiUD.MiU;

namespace MiUD.Tools;

[JsonSerializable(typeof(Middlewares.LatestReleaseInfo))]
[JsonSerializable(typeof(MangaSearchResponse))]
[JsonSerializable(typeof(MangaChaptersResponse))]
internal partial class Json : JsonSerializerContext
{
    private new static readonly    JsonSerializerOptions Options;

    static Json() => Options = new JsonSerializerOptions
    {
        TypeInfoResolver = Default,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };
}