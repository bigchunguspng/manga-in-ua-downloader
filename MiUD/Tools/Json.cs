using System.Text.Json.Serialization;
using MiUD.CLI.Console;
using MiUD.MiU;

namespace MiUD.Tools;

[JsonSerializable(typeof(Middlewares.LatestReleaseInfo))]
[JsonSerializable(typeof(MangaSearchResponse))]
[JsonSerializable(typeof(MangaChaptersResponse))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal partial class Json : JsonSerializerContext;