using System.CommandLine.Invocation;
using System.Text.RegularExpressions;
using MiUD.CLI.ConsoleExtensions;
using MiUD.Download;
using MiUD.MiU;
using Spectre.Console;
using TextCopy;
using Root = MiUD.CLI.Commands.RootCommandBuilder;

namespace MiUD.CLI.MangaRequestHandlers
{
    public partial class MangaInUaHandler : IMangaRequestHandler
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

        public string MANGA_WEBSITE => MiU_Client.URL;

        public bool CanHandleThis(string url) => _r_url.IsMatch(url);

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

            var query = result.GetValueForArgument(Root.Arg_URL);
            var print = result.GetValueForOption  (Root.Op_PrintUrl);

            MangaSearchResponse response = null!;
            await AnsiConsole.Status().StartAsync("...", async ctx =>
            {
                ctx.SetStatus("Пошук...", STATUS_COLOR);
                response = await _client.Search(query);
            });

            var count = response.Total;
            if (count == 0)
            {
                AnsiConsole.MarkupLine("\n[yellow]Нічого не знайдено.[/]\n");
                return;
            }
            
            AnsiConsole.MarkupLine($"\nЗа вашим запитом знайдено [blue]{count}[/] результат{Ending_UKR(count)}:");

            var items = response.Items;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var number = count > 1 ? (i + 1).ToString().PadLeft(2, ' ') + ". " : "    ";
                AnsiConsole.MarkupLineInterpolated($"\n{number}{item.Name} [blue]({item.Ch})[/]");
                AnsiConsole.MarkupLineInterpolated($"    [dim]{item.Year}[/]");
            }

            // todo total vs count
            // 1. search query, cache results & total
            // 2. create list
            // 3. if user scrolls to page with pending results - request this page

            if (count == 1) await SendLink(items[0].Url);
            else
            {
                var nothing = "[нічого]".EscapeMarkup();
                var selection = new SelectionPrompt<string>()
                {
                    Title = "[yellow]\nОберіть те, що вас цікавить:[/]",
                    PageSize = 10,
                    MoreChoicesText = "[dim](Прокрутіть вниз, щоб побачити більше варіантів)[/]"
                };
                selection.AddChoices(items.Select(x => x.Name.EscapeMarkup()));
                selection.AddChoice(nothing);

                var choice = AnsiConsole.Prompt(selection);
                if (choice == nothing)
                {
                    AnsiConsole.MarkupLine("\n[yellow]Розумію...[/]\n");
                }
                else await SendLink(items.First(x => choice == x.Name.EscapeMarkup()).GetAbsURL());
            }

            return;

            async Task SendLink(string url)
            {
                if (print)
                {
                    AnsiConsole.MarkupLine($"\n[yellow]Посилання:[/]\n[deeppink3]{url.EscapeMarkup()}[/]\n");
                }
                else
                {
                    await ClipboardService.SetTextAsync(url);
                    AnsiConsole.MarkupLine("\n[yellow]Посилання скопійовано до буферу обміну![/]\n");
                }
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

            URL = result.GetValueForArgument(Root.Arg_URL);

            Chapter       = result.GetValueForOption(Root.Op_Chapter);
            FromChapter   = result.GetValueForOption(Root.Op_ChapterFrom);
            ToChapter     = result.GetValueForOption(Root.Op_ChapterTo);
            Volume        = result.GetValueForOption(Root.Op_Volume);
            FromVolume    = result.GetValueForOption(Root.Op_VolumeFrom);
            ToVolume      = result.GetValueForOption(Root.Op_VolumeTo);
            Title         = result.GetValueForOption(Root.Op_Title);
            MakeDirectory = result.GetValueForOption(Root.Op_Directory) == false;
            Chapterize    = result.GetValueForOption(Root.Op_Chapterize);
            Wait          = result.GetValueForOption(Root.Op_Wait);
            Cbz           = result.GetValueForOption(Root.Op_Cbz);
            ListChapters  = result.GetValueForOption(Root.Op_ListChapters);
            ListSelected  = result.GetValueForOption(Root.Op_ListSelected);

            var only_tl   = result.GetValueForOption(Root.Op_OnlyTranslator);
            var pref_tl   = result.GetValueForOption(Root.Op_PreferTranslator);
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

            AnsiConsole.MarkupLine($"\nЗнайдено {N_CHAPTERS_OF_THIS_MANGA(response.Count, title)}");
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
}