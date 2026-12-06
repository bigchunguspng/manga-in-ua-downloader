using System.CommandLine.Invocation;
using System.Text;
using System.Text.RegularExpressions;
using MiUD.CLI.Console;
using MiUD.CLI.Spectre;
using MiUD.Download;
using MiUD.MiU;
using MiUD.Tools;
using Spectre.Console;
using TextCopy;

namespace MiUD.CLI.Commands;

public partial class Handler_MiU : IMangaResourceHandler
{
    private readonly Regex
        _r_url = new(@"^https?:\/\/manga\.in\.ua\/(?:(?:mangas)|(?:chapters))\/\S+");

    private readonly MiU_Client _client = new();

    private float Chapter, FromChapter, ToChapter;
    private float Volume,  FromVolume,  ToVolume;
    private bool  MakeDirectory, Chapterize, Cbz;
    private int   Wait;
    private string? Translator, Title;
    private bool   OnlyThisTranslator;
    private bool   ListChapters, ListSelected;
    private string URL = null!;

    public string MainPage_URL => MiU_Client.URL;

    public bool CanHandle(string url) => _r_url.IsMatch(url);

    // SEARCH

    public async Task<int> SearchAsync(InvocationContext context)
    {
        try
        {
            await SearchInternalAsync(context);

            return 0;
        }
        catch (Exception e)
        {
            AnsiConsole.MarkupLine(ReadableExceptionText(e));

            return -1;
        }
    }

    private async Task SearchInternalAsync(InvocationContext context)
    {
        AnsiConsole.MarkupLine("Виконую команду [yellow][[пошук манґи]][/]");

        var result = context.ParseResult;
        var query  = result.GetValueForArgument(Builder_Root.Arg_URL);

        var pages = new List<List<MangaDetails>>();
        var total        = 0;
        var page         = 1;
        var pages_loaded = 0;
        var pages_total  = 1;
        var picked_next  = false;
        int pad_id   = 1,
            pad_type = 2,
            pad_year = 2,
            pad_ch   = 2;

        var nothing = new MangaDetails { Id =  0, Name = "[dim]НІЧОГО[/]\n" };
        var cancel  = new MangaDetails { Id = -1 };
        var go_next = new MangaDetails { Id = -2, Name = "[dim]НАСТУПНА"  + " СТОРІНКА[/]\n" };
        var go_prev = new MangaDetails { Id = -3, Name = "[dim]ПОПЕРЕДНЯ" + " СТОРІНКА[/]\n" };

        REPEAT:

        var load_page = page > pages_loaded;
        if (load_page)
        {
            // make API call

            MangaSearchResponse response = null!;

            await AnsiConsole.Status().StartAsync("...", async ctx =>
            {
                ctx.SetStatus("Пошук...", STATUS_COLOR);
                response = await _client.Search(query, page);
                pages_loaded = page;
            });

            // handle 0 items results

            _ = total = response.Total;
            if (total == 0)
            {
                AnsiConsole.MarkupLine("\n[yellow]Нічого не знайдено.[/]\n");
                return;
            }

            // fix data

            var page_start_number = page == 1
                ? 1
                : 1 + pages[^1][^1].Id;
            for (var i = 0; i < response.Items.Count; i++)
            {
                var item = response.Items[i];
                item.Id = page_start_number + i;
                item.Ch = item.Ch.Replace(',', '.');
                item.St = item.St.ToLower();
                if (item.Type.IsNull_OrWhiteSpace()) item.Type = "--";
                if (item.Year.IsNull_OrWhiteSpace()) item.Year = "--";
                if (item.Ch  .IsNull_OrWhiteSpace()) item.Ch   = "--";
                if (item.St  .IsNull_OrWhiteSpace()) item.St   = "--";
            }

            pages.Add    (response.Items);
            pages_total = response.Pages;
        }

        if (pages_loaded == 1)
            AnsiConsole.MarkupLine($"\nЗа вашим запитом знайдено [blue]{total}[/] результат{Ending_UKR(total)}:");

        var items = pages[page - 1];

        pad_id   = Math.Max(pad_id  , items.Max(x => x.Id_Digits  ));
        pad_type = Math.Max(pad_type, items.Max(x => x.Type.Length));
        pad_year = Math.Max(pad_year, items.Max(x => x.Year.Length));
        pad_ch   = Math.Max(pad_ch  , items.Max(x => x.Ch  .Length));

        // handle 1 item response

        if (total == 1)
        {
            var item = items[0];
            AnsiConsole.MarkupLine("");
            AnsiConsole.Markup("  ");
            AnsiConsole.MarkupLine(GetMangaDetailsCard(item));
            await SendLink(item.Url);
            return;
        }

        // display selection prompt

        var selection_title =
            "\n[yellow]Оберіть те, що вас цікавить:[/]"
          + "\n[dim]↓↑ - навігація, ENTER - обрати, ESC - вихід.[/]"
          + (total > items.Count
                ? $"\n[dim]Сторінка {page} з {pages_total}.[/]"
                : "");
        var selection = new SelectionPrompt<MangaDetails>
        {
            Title           = selection_title,
            PageSize        = 10,
            MoreChoicesText = "[dim]Прокрутіть вниз, щоб побачити більше варіантів.[/]",
            CancelResult    = () => cancel,
            Converter       = GetMangaDetailsCard,
        };

        var has_prev = page > 1;
        var has_next = page < pages_total;
        var middle   = pages_loaded > page;
        var choices  = new List<MangaDetails>();
        if (has_prev)           choices.Add(go_prev);
        if (has_next && middle) choices.Add(go_next);
        if (choices.Count > 0)
        {
            if (picked_next) choices.Reverse();
            // ^ show last commited action first
        }
        choices              .AddRange(items);
        choices              .Add     (nothing);
        if (has_next) choices.Add     (go_next);

        selection.AddChoices(choices);

        // handle choice

        var      choice = AnsiConsole.Prompt(selection);
        if      (choice == cancel)  FinalizeSelection("\n[yellow]Операцію скасовано.[/]\n");
        else if (choice == nothing) FinalizeSelection("\n[yellow]Розумію...[/]\n");
        else if (choice == go_prev)
        {
            picked_next = false;
            page--;
            goto REPEAT;
        }
        else if (choice == go_next)
        {
            picked_next = true;
            page++;
            goto REPEAT;
        }
        else
        {
            FinalizeSelection();
            await SendLink(choice.GetAbsURL());
        }

        return;

        // SEARCH / LOCAL

        string GetMangaDetailsCard(MangaDetails item)
        {
            if (item.Id < 1) return new string(' ', 2 + pad_id) + item.Name;

            var st_color = GetTranslationStateStyle(item.St);
            var sb = new StringBuilder()
                .Append(' ', pad_id   - item.Id_Digits)
                .Append($"{item.Id}. ")
                .Append($"[white]{item.Name.EscapeMarkup()}[/]");
            if (item.Lic)   sb.Append(" [mediumpurple](ЛІЦЕНЗОВАНО)[/]");
            if (item.Adult) sb.Append(" [red1](18+)[/]");
            sb
                .Append('\n').Append(' ', pad_id + 4)
                .Append($"[dim]{item.Type}, [/]")
                .Append(' ', pad_type - item.Type.Length)
                .Append($"[dim]{item.Year}, [/]")
                .Append(' ', pad_year - item.Year.Length)
                .Append(' ', pad_ch   - item.Ch  .Length)
                .Append($"[blue]{item.Ch}[/][dim] розд., [/]")
                .Append($"[dim]переклад: [/][{st_color}]{item.St}[/]");
            return sb.ToString();
        }

        void FinalizeSelection(string? message = null)
        {
            var i = choices.IndexOf(choice);
            var window = i < choices.Count - 4
                ? choices.Skip(i - 5).Take    (10)
                : choices            .TakeLast(10);

            AnsiConsole.MarkupLine(selection_title);
            AnsiConsole.MarkupLine("");

            foreach (var item in window)
            {
                AnsiConsole.Markup(item.Id == choice.Id ? "> " : "  ");
                AnsiConsole.MarkupLine(GetMangaDetailsCard(item));
            }

            if (message != null)
                AnsiConsole.MarkupLine(message);
        }

        async Task SendLink(string url)
        {
            var copy_failed = false;
            var copy = result.GetValueForOption(Builder_Root.Op_PrintUrl) == false;
            if (copy)
            {
                try
                {
                    await ClipboardService.SetTextAsync(url);
                    AnsiConsole.MarkupLine("\n[yellow]Посилання скопійовано до буферу обміну![/]\n");
                }
                catch
                {
                    AnsiConsole.MarkupLine("\n[dim]Не вдалося скопіювати посилання.[/]");
                    copy_failed = true;
                }
            }

            if (!copy || copy_failed)
                AnsiConsole.MarkupLine($"\n[yellow]Посилання:[/]\n[deeppink3]{url.EscapeMarkup()}[/]\n");
        }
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
            AnsiConsole.MarkupLine(ReadableExceptionText(e));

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
        var pref_tl   = result.GetValueForOption(Builder_Root.Op_PreferTranslator);
        Translator         = only_tl ?? pref_tl;
        OnlyThisTranslator = only_tl != null;

        if      (MiU_Client.IsChapterPageURL(URL))
        {
            await SingleChapter_Download();
        }
        else if (MiU_Client.IsMangaPageURL(URL))
        {
            if (ListChapters) await Chapters_ListAll();
            else              await Chapters_ListOrDownload();
        }
        else return 1; // unexpected path

        return 0;
    }

    // ALL

    private async Task Chapters_ListAll()
    {
        AnsiConsole.MarkupLine("Виконую команду [yellow][[перелік всіх розділів]][/]");

        string?               title    = null;
        MangaChaptersResponse response = null!; 

        await AnsiConsole.Status().StartAsync("...", async ctx =>
        {
            ctx.SetStatus("Отримання інформації...", STATUS_COLOR);
            var task_response = _client.GetChapters  (URL);
            var task_title    = _client.GetMangaTitle(URL);
            await Task.WhenAll(task_response, task_title);
            response = await task_response;
            title    = await task_title;
        });

        var chapters     = MiU_Logic.GetChapters             (response.Chapters).ToList();
        var translations = MiU_Logic.GetTranslationsByChapter(response.Chapters);

        AnsiConsole.MarkupLine($"\nЗнайдено {N_CHAPTERS_OF_THIS_MANGA(chapters.Count, title)}");
        AnsiConsole.Write(ChaptersFoundTable(chapters, translations));
    }

    // FILTERED

    private async Task Chapters_ListOrDownload()
    {
        AnsiConsole.MarkupLine($"Виконую команду [yellow][[{(ListSelected ? "перелік" : "завантаження")} декількох розділів]][/]");

        string?               title    = null;
        MangaChaptersResponse response = null!;

        await AnsiConsole.Status().StartAsync("...", async ctx =>
        {
            ctx.SetStatus("Отримання інформації...", STATUS_COLOR);
            var task_response = _client.GetChapters  (URL);
            var task_title    = _client.GetMangaTitle(URL);
            await Task.WhenAll(task_response, task_title);
            response = await task_response;
            title    = await task_title;
        });

        var filter = new MangaFilter
        (
            Chapter < 0 ? new RangeF(FromChapter, ToChapter) : new RangeF(Chapter, Chapter),
            Volume  < 0 ? new RangeF(FromVolume,  ToVolume ) : new RangeF(Volume,  Volume ),
            Translator, OnlyThisTranslator
        );
        var chapters = MiU_Logic.GetChapters(response.Chapters, filter).ToList();
        if (chapters.Count == 0)
        {
            AnsiConsole.MarkupLine("\n[yellow]За вашим запитом не знайдено жодного розділу манґи, спробуйте прибрати зайві опції.\n[/]");
            return;
        }

        AnsiConsole.MarkupLine($"\nЗа вашим запитом знайдено {N_CHAPTERS_OF_THIS_MANGA(chapters.Count, title)}");
        AnsiConsole.Write(ChaptersFoundTable(chapters));

        if (ListSelected) return;

        // download

        var title_save = Title ?? title ?? UNNAMED_MANGA;
        var root = GetRootDirectory(title_save);

        Exception? exception = null;
        var downloading = new List<Task>(chapters.Count);
        var directories = new HashSet<string>();

        await GetChapterDownloadingProgress().StartAsync(async ctx =>
        {
            AnsiConsole.MarkupLine(DOWNLOAD_START(root));
            ProgressTask? progress = null;
            try
            {
                foreach (var volume in chapters.GroupBy(x => x.Volume))
                {
                    var vol = Path.Combine(root, VolumeDirectoryName(volume.Key));

                    foreach (var chapter in volume)
                    {
                        var path = Chapterize ? Path.Combine(vol, ChapterDirectoryName(chapter)) : vol;
                        directories.Add(path);

                        if (Wait > 0 && progress != null)
                        {
                            await Task.Delay(TimeSpan.FromSeconds(Wait));
                        }

                        progress = NewChapterProgressTask(ctx, chapter);
                        var pages = await _client.GetChapterPages(chapter.URL);

                        DownloadTask downloader = Cbz
                            ? new DownloadTask_Cbz(CbzFileName(title_save, chapter), root)
                            : new DownloadTask_Raw();

                        downloading.Add(downloader.Of(pages, path, chapter.Chapter, Chapterize).Run(progress));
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
        AnsiConsole.MarkupLine("Виконую команду [yellow][[завантаження одного розділу]][/]");

        string       title   = null!;
        List<string> pages   = null!;
        MangaChapter chapter = null!;

        await AnsiConsole.Status().StartAsync("...", async ctx =>
        {
            ctx.SetStatus("Отримання інформації...", STATUS_COLOR);
            var task_title   = Title != null
                ? Task.FromResult<string?>(Title)
                :              _client.GetMangaTitle    (URL);
            var task_pages   = _client.GetChapterPages  (URL);
            var task_chapter = _client.GetChapterDetails(URL);
            await Task.WhenAll(task_pages, task_chapter, task_title);
            title   = await task_title ?? UNNAMED_MANGA;
            pages   = await task_pages;
            chapter = await task_chapter;
        });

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

            await downloader.Of(pages, path, chapter.Chapter, Chapterize).Run(progress);

            if (Cbz) ClearEmptyDirectories(path);
        });

        AnsiConsole.MarkupLine("[green]Розділ завантажений![/]\n");
    }
}