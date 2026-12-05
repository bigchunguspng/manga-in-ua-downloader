using static System.StringComparison;

namespace MiUD.MiU;

public static class MiU_Logic
{
    private static IEnumerable<IGrouping<MangaChapterKey, MangaChapter>>? _translationsByChapter;

    private static IEnumerable<IGrouping<MangaChapterKey, MangaChapter>>
        MapChapters
        (List<ChapterDetails> api_chapters) => _translationsByChapter ??= api_chapters
        .Select(x => new MangaChapter
        {
            Volume  = float.TryParse(x.Tom.Replace(',', '.'), out var v) ? v : 1,
            Chapter = float.TryParse(x.Num.Replace(',', '.'), out var c) ? c : 1,
            Title   = string.IsNullOrWhiteSpace(x.Name) ? UNNAMED_CHAPTER : x.Name,
            URL        = x.GetAbsURL(),
            Translator = x.Team,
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

                    if (string.IsNullOrWhiteSpace(translation.Translator))
                    {
                        translation.Translator = UNNAMED_TL;
                    }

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
        (List<ChapterDetails> api_chapters)
    {
        return MapChapters(api_chapters)
            .Select(x => x.ToList())
            .ToList();
    }

    public static IEnumerable<MangaChapter> GetChapters
        (List<ChapterDetails> api_chapters, MangaFilter? filter = null)
    {
        var chapters = MapChapters(api_chapters).SelectMany(x => x);

        if (filter is not null)
            chapters = chapters.Where(filter.ChapterNumberIsRequested);

        if (filter is null 
         || filter.Translator is null)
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

    private static bool TranslatedBy(MangaChapter chapter, string translator)
    {
        return chapter.Translator
            .Contains(translator, InvariantCultureIgnoreCase);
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
    string? Translator,
    bool    OnlyThisTranslator
)
{
    public bool ChapterNumberIsRequested
        (MangaChapter c) =>
        Volumes .Includes(c.Volume)
     && Chapters.Includes(c.Chapter);
}

public readonly struct RangeF(float min, float max)
{
    public bool Includes(float x) => x >= min && x <= max;
}