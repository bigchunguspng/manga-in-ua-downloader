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
    public partial class MangaInUaHandler : MangaRequestHandler
    {
        private readonly Regex _url = new(@"^https?:\/\/manga\.in\.ua\/(?:(?:mangas)|(?:chapters))\/\S+");

        private readonly MiU_Client _client = new();
        
        private float Chapter, FromChapter, ToChapter;
        private int Volume, FromVolume, ToVolume;
        private int Wait;
        private bool MakeDirectory, Chapterize, Cbz;
        private string? Translator, Title;
        private bool OnlyThisTranslator;
        private bool ListChapters, ListSelected;
        private string URL = null!;

        public override string MANGA_WEBSITE => MiU_Client.URL;

        public override bool CanHandleThis(string url) => _url.IsMatch(url);

        // SEARCH

        public override async Task SearchAsync(InvocationContext context)
        {
            try
            {
                await SearchInternalAsync(context);
            }
            catch (Exception e)
            {
                AnsiConsole.MarkupLine(ReadableExceptionText(e));
            }
        }

        private async Task SearchInternalAsync(InvocationContext context)
        {
            AnsiConsole.MarkupLine("Виконую команду [yellow][[пошук манґи]][/]");

            var result = context.ParseResult;

            var query = result.GetValueForArgument(Root.URLArg).ToString();
            var print = result.GetValueForOption(Root.PrintUrlOption);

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

        public override async Task<int> InvokeAsync(InvocationContext context)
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

            URL = result.GetValueForArgument(Root.URLArg).ToString();

            Chapter     = result.GetValueForOption(Root.ChapterOption);
            FromChapter = result.GetValueForOption(Root.FromChapterOption);
            ToChapter   = result.GetValueForOption(Root.ToChapterOption);
            Volume      = result.GetValueForOption(Root.VolumeOption);
            FromVolume  = result.GetValueForOption(Root.FromVolumeOption);
            ToVolume    = result.GetValueForOption(Root.ToVolumeOption);

            Title         =  result.GetValueForOption(Root.TitleOption);
            MakeDirectory = !result.GetValueForOption(Root.DirectoryOption);
            Chapterize    =  result.GetValueForOption(Root.ChapterizeOption);
            Wait = result.GetValueForOption(Root.WaitOption);
            Cbz  = result.GetValueForOption(Root.CbzOption);
            ListChapters = result.GetValueForOption(Root.ListChaptersOption);
            ListSelected = result.GetValueForOption(Root.ListSelectedOption);

            var ot = result.GetValueForOption(Root.OnlyTranslatorOption);
            var pt = result.GetValueForOption(Root.PreferTranslatorOption);
            Translator = ot ?? pt;
            OnlyThisTranslator = pt is null;

            if      (MiU_Client.IsChapterPageURL(URL))
            {
                await DownloadSingleChapter();
            }
            else if (MiU_Client.IsMangaPageURL(URL))
            {
                if (ListChapters) await ListAllChapters();
                else              await DownloadOrListChapters();
            }
            else return 1;

            return 0;
        }

        // ALL

        private async Task ListAllChapters()
        {
            AnsiConsole.MarkupLine("Виконую команду [yellow][[перелік всіх розділів]][/]");

            string? title = null;
            MangaChaptersResponse response = null!; 

            await AnsiConsole.Status().StartAsync("...", async ctx =>
            {
                ctx.SetStatus("Отримання інформації...", STATUS_COLOR);
                var manga_id = MiU_Client.GetMangaId(URL);
                var task_response = _client.GetChapters(manga_id);
                var task_title    = _client.GetMangaTitle(URL);
                await Task.WhenAll(task_response, task_title);
                response = await task_response;
                title    = await task_title;
            });

            var chapters     = MiU_Logic.GetChaptersToDownload   (response.Chapters).ToList();
            var translations = MiU_Logic.GetTranslationsByChapter(response.Chapters);

            AnsiConsole.MarkupLine($"\nЗнайдено {N_CHAPTERS_OF_THIS_MANGA(response.Count, title)}");
            AnsiConsole.Write(ChaptersFoundTable(chapters, translations));
        }

        // FILTERED

        private async Task DownloadOrListChapters()
        {
            AnsiConsole.MarkupLine($"Виконую команду [yellow][[{(ListSelected ? "перелік" : "завантаження")} декількох розділів]][/]");
            
            List<MangaChapter> chapters = null!;
            string displayTitle = null!;

            await AnsiConsole.Status().StartAsync("...", async ctx =>
            {
                ctx.SetStatus("Отримання інформації...", STATUS_COLOR);
                var filter = new MangaFilter
                (
                    Chapter < 0 ? new RangeF(FromChapter, ToChapter) : new RangeF(Chapter, Chapter),
                    Volume  < 0 ? new RangeF(FromVolume,  ToVolume ) : new RangeF(Volume,  Volume ),
                    Translator, OnlyThisTranslator
                );
                var manga_id = MiU_Client.GetMangaId(URL);
                var response = await _client.GetChapters(manga_id);
                displayTitle = await _client.GetMangaTitle(URL);
                chapters     = MiU_Logic.GetChaptersToDownload(response.Chapters, filter).ToList();
            });

            if (chapters.Count == 0)
            {
                AnsiConsole.MarkupLine("\n[yellow]За вашим запитом не знайдено жодного розділу манґи, спробуйте прибрати зайві опції.\n[/]");
                return;
            }

            AnsiConsole.MarkupLine($"\nЗа вашим запитом знайдено {N_CHAPTERS_OF_THIS_MANGA(chapters.Count, displayTitle)}");
            AnsiConsole.Write(ChaptersFoundTable(chapters));

            if (ListSelected) return;


            var title = Title ?? displayTitle;
            var root = GetRootDirectory(title);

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
                                ? new CbzDownloadTask(CbzFileName(title, chapter), root)
                                : new RawDownloadTask();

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
                ? "[green]Манґа завантажена![/]\n"
                : $"[darkorange]Манґа завантажена частково.[/] Причина:{EXCEPTION_AS_REASON(exception)}";
            AnsiConsole.MarkupLine(message);
        }

        // SINGLE

        private async Task DownloadSingleChapter()
        {
            AnsiConsole.MarkupLine("Виконую команду [yellow][[завантаження одного розділу]][/]");
            
            MangaChapter chapter = null!;
            List<string> pages   = null!;
            string       title   = null!;

            await AnsiConsole.Status().StartAsync("...", async ctx =>
            {
                ctx.SetStatus("Отримання інформації...", STATUS_COLOR); ;
                pages   =          await _client.GetChapterPages  (URL);
                chapter =          await _client.GetChapterDetails(URL);
                title   = Title ?? await _client.GetMangaTitle    (URL);
            });

            var root = GetRootDirectory(title);
            var path = Path.Combine(root, VolumeDirectoryName(chapter.Volume));

            if (Chapterize) path = Path.Combine(path, ChapterDirectoryName(chapter));

            await GetChapterDownloadingProgress().StartAsync(async ctx =>
            {
                AnsiConsole.MarkupLine("\n" + DOWNLOAD_START(root));

                var progress = NewChapterProgressTask(ctx, chapter);

                DownloadTask downloader = Cbz
                    ? new CbzDownloadTask(CbzChapterName(title, chapter), root)
                    : new RawDownloadTask();

                await downloader.Of(pages, path, chapter.Chapter, Chapterize).Run(progress);

                if (Cbz) ClearEmptyDirectories(path);
            });

            AnsiConsole.MarkupLine("[green]Розділ завантажений![/]\n");
        }
    }
}