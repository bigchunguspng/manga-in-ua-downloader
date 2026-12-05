using MangaInUaDownloader.Model;

namespace MangaInUaDownloader.Services;

public record struct MangaChapterKey(float Volume, float Chapter);

public static class MiU_Logic
{
    private const string UNNAMED_TL = "[i]Інший переклад[/]";

    private static IEnumerable<IGrouping<MangaChapterKey, MangaChapter>>
        MapChapters
        (List<ChapterDetails> api_chapters) => api_chapters
        .Select(x => new MangaChapter
        {
            Volume  = float.TryParse(x.Tom, out var v) ? v : 1,
            Chapter = float.TryParse(x.Num, out var c) ? c : 1,
            Title   = string.IsNullOrWhiteSpace(x.Name) ? IMangaService.UNTITLED : x.Name,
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
                        .Any  (x => x.Translator.Equals(translation.Translator, StringComparison.OrdinalIgnoreCase));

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
        var translationsByChapter = MapChapters(api_chapters)
            .Select(x => x.ToList())
            .ToList();

        return translationsByChapter;
    }

    public static IEnumerable<MangaChapter> GetChaptersToDownload
        (List<ChapterDetails> api_chapters, MangaDownloadOptions? options = null)
    {
        var chapters = MapChapters(api_chapters).SelectMany(x => x);

        if (options is not null)
            chapters = chapters.Where(options.ChapterNumberIsSatisfying);

        if (options is null 
         || options.Translator is null)
            return chapters.Where(x => x.IsMainTranslation);

        if (options.DownloadOthers == false)
            return chapters.Where(x => TranslatedBy(x, options.Translator));

        // else: download all chapters, prefer <translator>
        return chapters
            .GroupBy(x => x.Chapter)
            .Select(g =>
                g.FirstOrDefault (x => TranslatedBy(x, options.Translator))
             ?? g.First          (x => x.IsMainTranslation));
    }

    private static bool TranslatedBy(MangaChapter chapter, string translator)
    {
        return chapter.Translator
            .Contains(translator, StringComparison.InvariantCultureIgnoreCase);
    }
}