using MiUD.Tools;
using static System.StringComparison;
using static System.StringSplitOptions;

namespace MiUD.MiU;

public static class MiU_Logic
{
    private static IEnumerable<IGrouping<MangaChapterKey, MangaChapter>>? _translationsByChapter;

    private static IEnumerable<IGrouping<MangaChapterKey, MangaChapter>>
        MapChapters
        (List<ChapterDetails> api_chapters) => _translationsByChapter ??= api_chapters
        .Select(x => new MangaChapter
        {
            Volume     = x.Tom.ParseF32(1),
            Chapter    = x.Num.ParseF32(1),
            Title      = x.Name.MakeNull_IfWhiteSpace() ?? UNNAMED_CHAPTER,
            Translator = x.Team,
            URL        = x.GetAbsURL(),
        })
        .GroupBy(x => new MangaChapterKey(x.Volume, x.Chapter))
        .Select(chapterTranslations =>
        {
            // force proper main/alt marking

            var i = 0;
            foreach (var translation in chapterTranslations)
            {
                translation.IsAlt = i++ > 0;
            }

            return chapterTranslations;
        })
        .Select(chapterTranslations =>
        {
            if (chapterTranslations.Count() > 1)
            {
                var i = 2;
                foreach (var translation in chapterTranslations.Skip(1))
                {
                    // fix unnamed alts

                    if (translation.Translator.IsNull_OrWhiteSpace())
                        translation.Translator = UNNAMED_TL;

                    // fix identical translator names for the same chapter

                    var otherTranslation_sameTranslator = chapterTranslations
                        .Where(x => x != translation)
                        .Any  (x => x.Translator.Equals(translation.Translator, OrdinalIgnoreCase));

                    if (otherTranslation_sameTranslator)
                    {
                        translation.Translator = $"{translation.Translator} ({i++})";
                    }
                }
            }

            return chapterTranslations;
        });

    public static List<List<MangaChapter>>
        GetTranslationsByChapter
        (List<ChapterDetails> api_chapters, MangaFilter filter)
    {
        return MapChapters(api_chapters)
            .Select(g => g.Where(filter.ChapterNumberIsRequested).ToList())
            .Where(x => x.Count > 0)
            .ToList();
    }

    public static IEnumerable<MangaChapter> GetChapters
        (List<ChapterDetails> api_chapters, MangaFilter filter)
    {
        var chapters = MapChapters(api_chapters)
            .SelectMany(x => x)
            .Where(filter.ChapterNumberIsRequested);

        if (filter.Translator is null)
            return chapters.Where(x => x.IsMainTranslation);

        if (filter.OnlyThisTranslator)
            return chapters.Where(x => TranslatedBy(x, filter.Translator));

        // else: download all chapters, prefer <translator>
        return chapters
            .GroupBy(x => x.Chapter)
            .Select(g =>
                g.FirstOrDefault (x => TranslatedBy(x, filter.Translator))
             ?? g.First          (x => x.IsMainTranslation));
    }

    private static string[]? _translators;

    private static bool TranslatedBy(MangaChapter chapter, string translator)
    {
        if (_translators != null || translator.Contains('/'))
        {
            _translators ??= translator.Split('/', RemoveEmptyEntries);
            return _translators.Any(Chapter_Translator_Contains);
        }

        return Chapter_Translator_Contains       (translator);

        bool   Chapter_Translator_Contains(string text)
            => chapter.Translator.Contains(text, InvariantCultureIgnoreCase);
    }
}

public record struct MangaChapterKey
(
    float Volume,
    float Chapter
);

public        class  MangaChapter
{
    public float  Volume;
    public float  Chapter;
    public string Title      = null!;
    public string URL        = null!;
    public string Translator = null!;
    public bool   IsAlt;

    public bool   IsMainTranslation => !IsAlt;
}

public record MangaFilter
(
    RangeF  Chapters,
    RangeF  Volumes,
    string? Translator         = null,
    bool    OnlyThisTranslator = false
)
{
    public bool Configured =>
        Chapters.Configured
     ||  Volumes.Configured
     || Translator != null;

    public bool ChapterNumberIsRequested
        (MangaChapter c) =>
        Volumes .Includes(c.Volume)
     && Chapters.Includes(c.Chapter);
}

public readonly struct RangeF(float min, float max)
{
    public bool Configured =>
        min != float.MinValue
     || max != float.MaxValue;

    public bool Includes(float x) => x >= min && x <= max;

    public static RangeF Create
        (float exactly, float min, float max) =>
        exactly < 0
            ? new RangeF(min, max)
            : new RangeF(exactly, exactly);
}