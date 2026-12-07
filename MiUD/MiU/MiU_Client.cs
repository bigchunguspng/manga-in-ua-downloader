using System.Text.Json;
using System.Text.RegularExpressions;
using MiUD.Tools;

namespace MiUD.MiU;

public class MiU_Client
{
    public const string URL = "https://manga.in.ua";

    private readonly HttpClient _client = new()
    {
        BaseAddress = new Uri(URL),
    };

    private static readonly Regex
        _r_chapter_page = new(@"<figure\s+class=""rp""\s+data-page="".+?"">\s*<img\s+src=""(.+?)"""),
        _r_type__m_page = new(@"<li\s+class=""mt-tag\s+mt-tag--type"">\s*(.+?)\s*</li>"),
        _r_title_m_page = new(@"<h1\s+class=""mt-title"">\s*(.+?)\s*</h1>"),
        _r_title_c_page = new(@"<b\s+class=""rd-back__title"">\s*(.+?)\s*</b>"),
        _r_other_c_page = new(@"<span\s+class=""rd-back__ch"">\s*[Рр]озділ\s+(.+?),\s+[Тт]ом\s+(.+?)(?:\s+[—-]\s+(.+?))?\s*</span>"),
        _r_url_manga_id = new(@"^https?:\/\/manga\.in\.ua\/mangas\/\S+?\/(\d+)"),
        _r_url_manga    = new(@"^https?:\/\/manga\.in\.ua\/mangas\/\S+"),
        _r_url_chapter  = new(@"^https?:\/\/manga\.in\.ua\/chapters\/\S+");

    public static bool   IsMangaPageURL(string url) => _r_url_manga  .IsMatch(url);
    public static bool IsChapterPageURL(string url) => _r_url_chapter.IsMatch(url);

    // LOGIC (simple)

    public static int
        GetMangaId
        (string manga_url)
    {
        var    match = _r_url_manga_id.Match(manga_url);
        return match.Success && int.TryParse(match.Groups[1].Value, out var id)
            ? id
            : throw new Exception("Failed to extract manga id from URL.");
    }

    public static string
        GetAbsoluteURL
        (string url)
    {
        return url.StartsWith(URL) ? url : $"{URL}{url}";
    }

    // LOGIC (HTTP calls)

    public async Task<string?>
        ResolveURL(int id)
    {
        var response = await _client
            .SendAsync(new HttpRequestMessage(HttpMethod.Head, $"/-/{id}-.html"));
        return response.RequestMessage?.RequestUri?.ToString();
    }

    public async Task<MangaSearchResponse>
        Search
        (string query, int page = 1)
    {
        var json = await _client
            .GetAsync($"/engine/ajax/mgsearch.php?mode=page&q={query}&page={page}")
            .ReadContent();
        var    data = JsonSerializer.Deserialize(json, Json.Default.MangaSearchResponse);
        return data ?? throw new Exception("Failed to parse API response.");
    }

    public async Task<MangaChaptersResponse>
        GetChapters
        (string manga_url)
    {
        var manga_id = GetMangaId (manga_url);
        return await   GetChapters(manga_id);
    }

    public async Task<MangaChaptersResponse>
        GetChapters
        (int manga_id)
    {
        var json = await _client
            .PostAsync($"/engine/ajax/controller.php?mod=mgchapters&news_id={manga_id}", null)
            .ReadContent();
        var    data = JsonSerializer.Deserialize(json, Json.Default.MangaChaptersResponse);
        return data ?? throw new Exception("Failed to parse API response.");
    }

    public async Task<string?>
        GetMangaType
        (string manga_url)
    {
        var html = await GetHTML_Cached(manga_url);

        var    match = _r_type__m_page.Match(html);
        return match.Success
            ?  match.Groups[1].Value
            : null;
    }

    public async Task<string?>
        GetMangaTitle
        (string url)
    {
        var regex = IsMangaPageURL(url)
            ? _r_title_m_page
            : _r_title_c_page;

        var html = await GetHTML_Cached(url);

        var    match = regex.Match(html);
        return match.Success
            ?  match.Groups[1].Value
            : null;
    }

    public async Task<List<string>>
        GetChapterPages
        (string chapter_url)
    {
        var html = await GetHTML_Cached(chapter_url);

        var    matches = _r_chapter_page.Matches(html);
        return matches.Select(x => $"{URL}{x.Groups[1].Value}").ToList();
    }

    public async Task<MangaChapter>
        GetChapterDetails
        (string chapter_url)
    {
        var html = await GetHTML_Cached(chapter_url);

        var match_o = _r_other_c_page.Match(html);
        var chapter = new MangaChapter
        {
            Volume  = match_o.Groups[2].Value.ParseF32(1),
            Chapter = match_o.Groups[1].Value.ParseF32(1),
            Title   = match_o.Groups[3].Value.MakeNull_IfWhiteSpace() ?? UNNAMED_CHAPTER,
            URL        = null!,
            Translator = null!,
            IsAlt      = false,
        };

        return chapter;
    }

    // CACHE

    private async Task<string> GetHTML_Cached(string url)
    {
        lock (_cache)
        {
            if (_cache.ContainsKey(url) == false)
                _cache[url] = new(_client.GetAsync(url).ReadContent());
        }

        return await _cache[url].Value;
    }

    private readonly Dictionary<string, Lazy<Task<string>>> _cache = [];
}

public class MangaSearchResponse
{
    public int                Total { get; set; }
    public int                Pages { get; set; }
    public List<MangaDetails> Items { get; set; } = [];
}

public class MangaDetails
{
    public int    Num   { get; set; }
    public int    Id    { get; set; }       // 189,
    public string Name  { get; set; } = ""; // "Доктор Стоун",
    public string Type  { get; set; } = ""; // "Манґа",
    public string St    { get; set; } = ""; // "Триває",
    public string Year  { get; set; } = ""; // "2017",
    public string Ch    { get; set; } = ""; // "59 (88)",
    public string Url   { get; set; } = ""; // "/mangas/prigodi/189-dr-stone.html",
    public bool   Adult { get; set; }       // false,
    public bool   Lic   { get; set; }       // false, // NOTE-2026-12-06: isn't returned by the used endpoint.

    public int     Id_Digits  => Math.Max(1, (int)Math.Log10(Id ) + 1);
    public int    Num_Digits  => Math.Max(1, (int)Math.Log10(Num) + 1);

    public string GetAbsURL() => MiU_Client.GetAbsoluteURL(Url);
}

public class MangaChaptersResponse
{
    public int                  Count    { get; set; }
    public List<ChapterDetails> Chapters { get; set; } = [];
}

public class ChapterDetails
{
 // public int    Id   { get; set; }       // 57415
    public string Tom  { get; set; } = ""; // "102"
    public string Num  { get; set; } = ""; // "1034"
    public string Name { get; set; } = ""; // "Санджі проти Квіна"
    public string Link { get; set; } = ""; // "https://manga.in.ua/chapters/57415-van-pis-tom-102-rozdil-1034.html"
    public string Team { get; set; } = ""; // "Dfuz Studio"
 // public bool   Alt  { get; set; }       // false

    public string GetAbsURL() => MiU_Client.GetAbsoluteURL(Link);
}