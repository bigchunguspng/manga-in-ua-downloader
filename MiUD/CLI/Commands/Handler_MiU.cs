using System.CommandLine.Invocation;
using System.Text.RegularExpressions;
using MiUD.CLI.Console;
using MiUD.CLI.Spectre;
using MiUD.Download;
using MiUD.MiU;
using Spectre.Console;

namespace MiUD.CLI.Commands;

public partial class Handler_MiU : IMangaResourceHandler
{
    private readonly Regex
        _r_int = new(@"^\d+"),
        _r_url = new(@"^(?:(\d+)|https?:\/\/manga\.in\.ua\/(?:(?:mangas)|(?:chapters))\/\S+)");

    private readonly MiU_Client _client = new();

    private float  Chapter, FromChapter, ToChapter;
    private float  Volume,  FromVolume,  ToVolume;
    private bool   MakeDirectory, Chapterize, Cbz;
    private int    Wait;
    private string? Translator, Title;
    private bool   OnlyThisTranslator;
    private bool   ListChapters, ListSelected;
    private string URL = null!;

    public string MainPage_URL => MiU_Client.URL;

    public bool CanHandle(string url)
    {
        var match = _r_url.Match(url);
        if (match.Success)
        {
            var    g1 = match.Groups[1];
            return g1.Success == false         // URL match
             || int.TryParse(g1.Value, out _); //  id match
        }

        return false;
    }

    // LIST / DOWNLOAD

    public int Invoke(InvocationContext context)
    {
        return InvokeAsync(context).Result;
    }

    public async Task<int> InvokeAsync(InvocationContext context)
    {
        try
        {
            return await InvokeInternalAsync(context);
        }
        catch (Exception e)
        {
            AnsiConsole.MarkupLine(e.ReadableText());

            return -1;
        }
    }

    private async Task<int> InvokeInternalAsync(InvocationContext context)
    {
        var result = context.ParseResult;

        URL = result.GetValueForArgument(Builder_Root.Arg_URL);

        Chapter       = result.GetValueForOption(Builder_Root.Op_Chapter);
        FromChapter   = result.GetValueForOption(Builder_Root.Op_ChapterFrom);
        ToChapter     = result.GetValueForOption(Builder_Root.Op_ChapterTo);
        Volume        = result.GetValueForOption(Builder_Root.Op_Volume);
        FromVolume    = result.GetValueForOption(Builder_Root.Op_VolumeFrom);
        ToVolume      = result.GetValueForOption(Builder_Root.Op_VolumeTo);
        Title         = result.GetValueForOption(Builder_Root.Op_Title);
        MakeDirectory = result.GetValueForOption(Builder_Root.Op_Directory) == false;
        Chapterize    = result.GetValueForOption(Builder_Root.Op_Chapterize);
        Wait          = result.GetValueForOption(Builder_Root.Op_Wait);
        Cbz           = result.GetValueForOption(Builder_Root.Op_Cbz);
        ListChapters  = result.GetValueForOption(Builder_Root.Op_ListChapters);
        ListSelected  = result.GetValueForOption(Builder_Root.Op_ListSelected);

        var only_tl   = result.GetValueForOption(Builder_Root.Op_OnlyTranslator);
        var pref_tl   = result.GetValueForOption(Builder_Root.Op_PrefTranslator);
        Translator         = only_tl ?? pref_tl;
        OnlyThisTranslator = only_tl != null;


        var match = _r_int.Match(URL);
        if (match.Success && int.TryParse(match.Value, out var id))
        {
            URL = await WithStatus_ResolveURL(id) ?? "";
        }

        if      (MiU_Client.IsChapterPageURL(URL))
        {
            await SingleChapter_Download();
        }
        else if (MiU_Client.IsMangaPageURL(URL))
        {
            if (ListChapters) await Chapters_ListAll();
            else              await Chapters_ListOrDownload();
        }
        else
        {
            AnsiConsole.MarkupLine("\n[yellow]Отримане посилання не вказує на манґу чи її розділ.\n[/]");
            return 1;
        }

        return 0;
    }

    // ALL

    private async Task Chapters_ListAll()
    {
        var filter = new MangaFilter
        (
            RangeF.Create(Chapter, FromChapter, ToChapter),
            RangeF.Create(Volume , FromVolume , ToVolume )
        );

        var how_many = filter.Configured ? "декількох" : "всіх";
        AnsiConsole.MarkupLine($"Виконую [yellow][[перелік {how_many} розділів]][/] [dim][[всі переклади]][/]");

        var (title, type, response) = await WithStatus_GetMangaInfo();

        if (response.Chapters.Count == 0)
        {
            AnsiConsole.MarkupLine(RIP_ALEXANDRIA(title, type));
            return;
        }

        var chapters     = MiU_Logic.GetChapters             (response.Chapters, filter).ToList();
        var translations = MiU_Logic.GetTranslationsByChapter(response.Chapters, filter);
        if (chapters.Count == 0)
        {
            AnsiConsole.MarkupLine(NO_CHAPTERS_FOUND());
            return;
        }

        var cc = chapters.Count;
        var tc = translations.Sum(x => x.Count);
        AnsiConsole.MarkupLine($"\nЗнайдено {N_CHAPTERS(cc)}{N_TRANSLATIONS(tc, cc)}{OF_MANGA(title, type)}:");
        AnsiConsole.Write(ChaptersFoundTable(chapters, translations));
    }

    // FILTERED

    private async Task Chapters_ListOrDownload()
    {
        var filter = new MangaFilter
        (
            RangeF.Create(Chapter, FromChapter, ToChapter),
            RangeF.Create(Volume , FromVolume , ToVolume ),
            Translator, OnlyThisTranslator
        );

        var action = ListSelected ? "перелік" : "завантаження";
        var how_many = filter.Configured ? "декількох" : "всіх";
        AnsiConsole.MarkupLine($"Виконую [yellow][[{action} {how_many} розділів]][/]");

        var (title, type, response) = await WithStatus_GetMangaInfo();

        if (response.Chapters.Count == 0)
        {
            AnsiConsole.MarkupLine(RIP_ALEXANDRIA(title, type));
            return;
        }

        var chapters = MiU_Logic.GetChapters(response.Chapters, filter).ToList();
        if (chapters.Count == 0)
        {
            AnsiConsole.MarkupLine(NO_CHAPTERS_FOUND());
            return;
        }

        AnsiConsole.MarkupLine($"\nЗнайдено {N_CHAPTERS(chapters.Count)}{OF_MANGA(title, type)}:");
        AnsiConsole.Write(ChaptersFoundTable(chapters));

        if (ListSelected) return;

        // download

        var title_save = Title ?? title ?? UNNAMED_MANGA;
        var root_dir   = GetRootDirectory(title_save);

        Exception? exception = null;
        var downloading = new List<Task>(chapters.Count);
        var directories = new HashSet<string>();

        await GetChapterDownloadingProgress().StartAsync(async ctx =>
        {
            AnsiConsole.MarkupLine(DOWNLOAD_START(root_dir));
            ProgressTask? progress = null;
            try
            {
                var pad_v = chapters.DistinctBy(x => x.Volume ).Max(x => $"{x.Volume }".Length);
                var pad_c = chapters.DistinctBy(x => x.Chapter).Max(x => $"{x.Chapter}".Length);

                foreach (var volume in chapters.GroupBy(x => x.Volume))
                {
                    var vol_dir = Path.Combine(root_dir, VolumeDirectoryName(volume.Key));

                    foreach (var chapter in volume)
                    {
                        var translations = volume.Count(x => x.Chapter == chapter.Chapter);
                        var translator = translations > 1 ? $", {chapter.Translator}" : null;
                        // ^ yes, you can download different translations of the same chapter

                        var path = Chapterize
                            ? Path.Combine(vol_dir, ChapterDirectoryName(chapter, translator))
                            :              vol_dir;
                        directories.Add(path);

                        if      (Wait > 0 && progress != null)
                        {
                            await Task.Delay(TimeSpan.FromSeconds(Wait));
                        }
                        else if (Wait < 0 && downloading.Count > 0)
                        {
                            await downloading[^1];
                        }

                        progress = NewChapterProgressTask(ctx, chapter, pad_v, pad_c);
                        var pages = await _client.GetChapterPages(chapter.URL);

                        DownloadTask downloader = Cbz
                            ? new DownloadTask_Cbz(CbzFileName(title_save, chapter, translator), root_dir)
                            : new DownloadTask_Raw();

                        downloader.Setup(pages, path, chapter.Chapter, Chapterize, translator);
                        downloading.Add(downloader.Run(progress));
                    }
                }
            }
            catch (Exception e)
            {
                exception = e;
                progress?.SetStatus("[darkorange]Terminated ⨯[/]");
            }

            await Task.WhenAll(downloading);

            if (Cbz)
                foreach (var directory in directories)
                    ClearEmptyDirectories(directory);
        });

        var message = downloading.Count == chapters.Count
            ?       "[green]Манґа завантажена![/]\n"
            : $"[darkorange]Манґа завантажена частково.[/] Причина:{EXCEPTION_AS_REASON(exception)}";
        AnsiConsole.MarkupLine(message);
    }

    // SINGLE

    private async Task SingleChapter_Download()
    {
        AnsiConsole.MarkupLine("Виконую [yellow][[завантаження одного розділу]][/]");

        var (title, pages, chapter) = await WithStatus_GetChapterInfo();

        if (pages.Count == 0)
        {
            AnsiConsole.MarkupLine(LITERALLY_1984());
            return;
        }

        var root = GetRootDirectory(title);
        var path = Path.Combine(root, VolumeDirectoryName(chapter.Volume));

        if (Chapterize) path = Path.Combine(path, ChapterDirectoryName(chapter));

        await GetChapterDownloadingProgress().StartAsync(async ctx =>
        {
            AnsiConsole.MarkupLine("\n" + DOWNLOAD_START(root));

            var progress = NewChapterProgressTask(ctx, chapter);

            DownloadTask downloader = Cbz
                ? new DownloadTask_Cbz(CbzChapterName(title, chapter), root)
                : new DownloadTask_Raw();

            await downloader.Setup(pages, path, chapter.Chapter, Chapterize).Run(progress);

            if (Cbz) ClearEmptyDirectories(path);
        });

        AnsiConsole.MarkupLine("[green]Розділ завантажений![/]\n");
    }

    // STATUS WRAPPERS

    private async Task<string?> WithStatus_ResolveURL
        (int id) => await AnsiConsole.Status().StartAsync("...", async ctx =>
    {
        ctx.SetStatus("Перенаправлення...", STATUS_COLOR);
        return await _client.ResolveURL(id);
    });

    private async Task<(string? title, string? type, MangaChaptersResponse response)>
        WithStatus_GetMangaInfo
        () => await AnsiConsole.Status().StartAsync("...", async ctx =>
    {
        ctx.SetStatus("Отримання інформації...", STATUS_COLOR);
        var task_title    = _client.GetMangaTitle(URL);
        var task_type     = _client.GetMangaType (URL);
        var task_response = _client.GetChapters  (URL);
        await Task.WhenAll(task_title, task_type, task_response);
        return (await task_title, await task_type, await task_response);
    });

    private async Task<(string title, List<string> pages, MangaChapter chapter)>
        WithStatus_GetChapterInfo
        () => await AnsiConsole.Status().StartAsync("...", async ctx =>
    {
        ctx.SetStatus("Отримання інформації...", STATUS_COLOR);
        var task_title   = Title != null
            ? Task.FromResult<string?>(Title)
            :              _client.GetMangaTitle    (URL);
        var task_pages   = _client.GetChapterPages  (URL);
        var task_chapter = _client.GetChapterDetails(URL);
        await Task.WhenAll(task_title, task_pages, task_chapter);
        return (await task_title ?? UNNAMED_MANGA, await task_pages, await task_chapter);
    });
}