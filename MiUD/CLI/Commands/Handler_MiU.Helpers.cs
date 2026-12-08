using MiUD.CLI.Spectre;
using MiUD.MiU;
using Spectre.Console;
using Spectre.Console.Rendering;
using static System.StringComparison;

namespace MiUD.CLI.Commands;

public partial class Handler_MiU
{
    #region USER INTERFACE

    private static string GetTranslationStateStyle(string st)
    {
        return st.StartsWith("Тр", OrdinalIgnoreCase) ? "blue" : "dim";
    }

    private static string GetVolumeBoxPart
        (float volume, bool first, bool last)
    {
        if (first)
        {
            var   s = $"{volume}";
            return last
                ? s.PadLeft(3, '─').PadRight(4, '─')
                : s.PadLeft(2, '─').PadRight(3, '┐').PadLeft(4, '┌');
        }
        if (!last) return "│  │";
        else       return "└──┘";
    }

    private static string GetChapterRowStyle
        (List<float> volumes, float volume)
    {
        return volumes.Count == 1
            ? "default"
            : (volumes.IndexOf(volume) % 4) switch
            {
                0 => "gold1",
                1 => "khaki1",
                2 => "gold1",
                3 => "orange3",
                _ => throw new ArgumentOutOfRangeException(),
            };
    }

    private static Table ChaptersFoundTable
        (List<MangaChapter> chapters, List<List<MangaChapter>>? translationsByChapter = null)
    {
        var count = chapters.Count;

        var table = CreateChaptersTable();
        if (translationsByChapter != null)
            table.AddColumn(new TableColumn("ALT"));

        var volumes = chapters
            .DistinctBy(x => x.Volume)
            .Select    (x => x.Volume)
            .ToList();

        for (var i = 0; i < count; i++)
        {
            var chapter = chapters[i];
            var first = i == 0         || chapters[i - 1].Volume != chapter.Volume;
            var last  = i == count - 1 || chapters[i + 1].Volume != chapter.Volume;

            var style = GetChapterRowStyle(volumes, chapter.Volume);

            List<IRenderable> row =
            [
                new Markup($"[{style}]{GetVolumeBoxPart(chapter.Volume, first, last)}[/]"),
                new Markup($"[{style}]{chapter.Chapter   }[/]"),
                new Markup($"[{style}]{chapter.Title     }[/]"),
                new Markup($"[{style}]{chapter.Translator}[/]"),
            ];

            if (translationsByChapter != null)
            {
                var chapterTranslations = translationsByChapter[i];
                if (chapterTranslations.Count > 1)
                {
                    var alts = chapterTranslations.Skip(1).Select(x => x.Translator);
                    row.Add(new Markup($"[{style}]{string.Join("; ", alts)}[/]"));
                }
            }
            table.AddRow(row);
        }

        return table;
    }

    private static Table CreateChaptersTable()
    {
        return new Table().BorderColor(Color.White).Border(TableBorder.Simple)
            .AddColumn(new TableColumn("VOL").RightAligned().NoWrap())
            .AddColumn(new TableColumn("CH" ).RightAligned().NoWrap())
            .AddColumn(new TableColumn("TITLE"))
            .AddColumn(new TableColumn("TRANSLATED BY"));
    }

    private static Progress GetChapterDownloadingProgress()
    {
        var columns = new ProgressColumn[]
        {
            new        TaskNameColumn(),
            new     ProgressBarColumn { CompletedStyle = Color.Olive },
            new PagesDownloadedColumn(),
            new         SpinnerColumn(),
            new      TaskStatusColumn(),
        };
        return AnsiConsole.Progress().Columns(columns);
    }

    private static ProgressTask NewChapterProgressTask
        (ProgressContext ctx, MangaChapter chapter, int pad_v = 0, int pad_c = 0)
    {
        var v = $"{chapter.Volume }".PadLeft(pad_v);
        var c = $"{chapter.Chapter}".PadLeft(pad_c);
        return ctx.AddTask($"Том {v}. Розділ {c}:", maxValue: double.NaN);
    }

    #endregion

    #region STRINGS

    private static string EXCEPTION_AS_REASON(Exception? e)
    {
        return e is null ? " невідома\n" : $"\n{e.ReadableText()}";
    }

    private static string N_CHAPTERS(int count)
    {
        return $"[blue]{count} розділ{Ending_UKR(count)}[/]";
    }

    private static string N_TRANSLATIONS(int count, int chapter_count)
    {
        return count == chapter_count
            ? ""
            : $" [dim]({count} переклад{Ending_UKR(count)})[/]";
    }

    private static string OF_MANGA(string? title, string? type)
    {
        return title is null
            ? ""
            : $" {Type_Possessive(type)} [yellow]\"{title.EscapeMarkup()}\"[/]";
    }

    private static string RIP_ALEXANDRIA
        (string? title, string? type)
    {
        return $"\nНе знайдено жодного розділу{OF_MANGA(title, type)}."
          +     "\n[mediumpurple]Ймовірно тайтл було ліцензовано.[/]\n";
    }

    private static string LITERALLY_1984()
    {
        return "\nНа сторінці розділу не знайдено жодної сторінки."
          +    "\n[mediumpurple]Ймовірно тайтл було ліцензовано.[/]\n";
    }

    private static string NO_CHAPTERS_FOUND()
    {
        return "\n[yellow]Не знайдено жодного розділу, спробуйте прибрати зайві опції.[/]\n";
    }

    private string DOWNLOAD_START(string path)
    {
        var dir = MakeDirectory
            ?         $"теки [yellow]\"[link]{path.EscapeMarkup()}[/]\"[/]"
            : "поточної теки";
        return $"Розпочинаю завантаження до {dir}.";
    }

    private static string Ending_UKR(int n)
    {
        n = n % 100;
        if (n      is >= 5 and <= 20) return "ів";
        if (n % 10 == 1)              return "";
        if (n % 10 is >= 2 and <=  4) return "и";

        return "ів";
    }

    private static string Type_Possessive
        (string? type) => type?.ToLower() switch
    {
        "манґа"      => "манґи",
        "манхва"     => "манхви",
        "маньхва"    => "маньхви",
        "вебманхва"  => "вебманхви",
        "вебманьхва" => "вебманьхви",
        "ваншот"     => "ваншоту",
        "доджінші"   => "доджінші",
        "мальопис"   => "мальопису",
        _            => "манґи",
    };

    #endregion

    #region PATH

    private string GetRootDirectory(string title)
    {
        return MakeDirectory
            ? Directory.CreateDirectory(RemoveIllegalChars(title)).FullName
            : Environment.CurrentDirectory;
    }

    private static string  VolumeDirectoryName(float n) => $"Том {n}";

    private static string ChapterDirectoryName(MangaChapter chapter)
    {
        var name = chapter.Title == UNNAMED_CHAPTER
            ? $"Розділ {chapter.Chapter}"
            : $"Розділ {chapter.Chapter} - {chapter.Title}";

        return RemoveIllegalChars(name);
    }

    private static string CbzChapterName
        (string title, MangaChapter chapter) =>
        $"{RemoveIllegalChars(title)} - Том {chapter.Volume}. Розділ {chapter.Chapter}.cbz";

    private static string CbzVolumeName
        (string title, MangaChapter chapter) =>
        $"{RemoveIllegalChars(title)} - Том {chapter.Volume}.cbz";

    private string CbzFileName
        (string title, MangaChapter chapter) =>
        Chapterize
            ? CbzChapterName(title, chapter)
            : CbzVolumeName (title, chapter);

    private static string RemoveIllegalChars(string pathPart)
    {
        var chars = Path.GetInvalidFileNameChars();
        return string.Join("", pathPart.Split(chars));
    }

    #endregion

    #region CLEANING

    private void ClearEmptyDirectories(string chapterLocation)
    {
        DeleteEmptyDirectory(chapterLocation);
        if (Chapterize)
            DeleteEmptyDirectory(Path.GetDirectoryName(chapterLocation)!);
    }

    private static void DeleteEmptyDirectory(string path)
    {
        var dir_empty = Directory.EnumerateFileSystemEntries(path).Any() == false;
        if (dir_empty)  Directory.Delete(path);
    }

    #endregion
}