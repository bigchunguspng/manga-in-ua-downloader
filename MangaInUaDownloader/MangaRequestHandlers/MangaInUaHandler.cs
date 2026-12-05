using System.CommandLine.Invocation;
using System.Text.RegularExpressions;
using MangaInUaDownloader.Downloaders;
using MangaInUaDownloader.Model;
using MangaInUaDownloader.Services;
using MangaInUaDownloader.Utils;
using MangaInUaDownloader.Utils.ConsoleExtensions;
using Spectre.Console;
using Spectre.Console.Rendering;
using TextCopy;
using Root = MangaInUaDownloader.Commands.RootCommandBuilder;

namespace MangaInUaDownloader.MangaRequestHandlers
{
    public class MangaInUaHandler : MangaRequestHandler
    {
        private readonly Regex _url = new(@"^https?:\/\/manga\.in\.ua\/(?:(?:mangas)|(?:chapters))\/\S+");

        private readonly MiU_Client _client = new();
        
        private float Chapter, FromChapter, ToChapter;
        private int Volume, FromVolume, ToVolume;
        private int Wait;
        private bool MakeDirectory, Chapterize, Cbz;
        private string? Translator, Title;
        private bool DownloadOtherTranslators;
        private bool ListChapters, ListSelected;
        private string URL = null!;

        public MangaInUaHandler(IMangaService mangaService)
        {
            // _mangaService = mangaService;
        }

        public override string MANGA_WEBSITE => "https://manga.in.ua";

        public override bool CanHandleThis(string url) => _url.IsMatch(url);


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
                DefaultStatus(ctx).SetStatus("Пошук...");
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
            DownloadOtherTranslators = ot is null;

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


        // WORKS!
        private async Task ListAllChapters()
        {
            AnsiConsole.MarkupLine("Виконую команду [yellow][[перелік всіх розділів]][/]");

            string? title = null;
            MangaChaptersResponse response = null!; 

            await AnsiConsole.Status().StartAsync("...", async ctx =>
            {
                DefaultStatus(ctx).SetStatus("Отримання інформації...");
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

        // WORKS!
        private async Task DownloadOrListChapters()
        {
            AnsiConsole.MarkupLine($"Виконую команду [yellow][[{(ListSelected ? "перелік" : "завантаження")} декількох розділів]][/]");
            
            List<MangaChapter> chapters = null!;
            string displayTitle = null!;

            await AnsiConsole.Status().StartAsync("...", async ctx =>
            {
                DefaultStatus(ctx).SetStatus("Отримання інформації...");
                var options = new MangaDownloadOptions
                (
                    Chapter < 0 ? new RangeF(FromChapter, ToChapter) : new RangeF(Chapter, Chapter),
                    Volume  < 0 ? new RangeF(FromVolume,  ToVolume ) : new RangeF(Volume,  Volume ),
                    Translator, DownloadOtherTranslators
                );
                var manga_id = MiU_Client.GetMangaId(URL);
                var response = await _client.GetChapters(manga_id);
                displayTitle = await _client.GetMangaTitle(URL);
                chapters     = MiU_Logic.GetChaptersToDownload(response.Chapters, options).ToList();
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


        // WORKS!
        private async Task DownloadSingleChapter()
        {
            AnsiConsole.MarkupLine("Виконую команду [yellow][[завантаження одного розділу]][/]");
            
            MangaChapter chapter = null!;
            List<string> pages   = null!;
            string       title   = null!;

            await AnsiConsole.Status().StartAsync("...", async ctx =>
            {
                DefaultStatus(ctx).SetStatus("Отримання інформації...");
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


        #region USER INTERFACE

        private StatusStatus DefaultStatus(StatusContext ctx) => new(ctx, "yellow");

        private string GetVolumeBoxPart(float volume, bool first, bool last)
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

        private string GetChapterRowStyle(List<float> volumes, float volume)
        {
            return volumes.Count == 1
                ? "default"
                : (volumes.IndexOf(volume) % 4) switch
                {
                    0 => "gold1",
                    1 => "khaki1",
                    2 => "gold1",
                    3 => "orange3",
                    _ => throw new ArgumentOutOfRangeException()
                };
        }

        private Table ChaptersFoundTable(List<MangaChapter> chapters, List<List<MangaChapter>>? translationsByChapter = null)
        {
            var altsPassed = translationsByChapter != null;

            var count = chapters.Count;
            var table = CreateChaptersTable();
            if (altsPassed)
            {
                table.AddColumn(new TableColumn("ALT"));
            }

            var volumes = chapters.DistinctBy(c => c.Volume).Select(x => x.Volume).ToList();

            for (var i = 0; i < count; i++)
            {
                var chapter = chapters[i];
                var first = i == 0         || chapters[i - 1].Volume != chapter.Volume;
                var last  = i == count - 1 || chapters[i + 1].Volume != chapter.Volume;

                var style = GetChapterRowStyle(volumes, chapter.Volume);

                List<IRenderable> row = new()
                {
                    new Markup($"[{style}]{GetVolumeBoxPart(chapter.Volume, first, last)}[/]"),
                    new Markup($"[{style}]{chapter.Chapter}[/]"),
                    new Markup($"[{style}]{chapter.Title}[/]"),
                    new Markup($"[{style}]{chapter.Translator}[/]")
                };

                if (altsPassed)
                {
                    if (i >= translationsByChapter.Count)
                    {
                        Console.WriteLine("BALLS");
                    }
                    var translations = translationsByChapter![i];
                    if (translations.Count > 1)
                    {
                        var alts = translations.Skip(1).Select(x => x.Translator);
                        row.Add(new Markup($"[{style}]{string.Join("; ", alts)}[/]"));
                    }
                }
                table.AddRow(row);
            }

            return table;
        }

        private Table CreateChaptersTable()
        {
            return new Table().BorderColor(Color.White).Border(TableBorder.Simple)
                .AddColumn(new TableColumn("VOL").RightAligned())
                .AddColumn(new TableColumn("CH" ).RightAligned())
                .AddColumn(new TableColumn("TITLE"))
                .AddColumn(new TableColumn("TRANSLATED BY"));
        }

        private Progress GetChapterDownloadingProgress()
        {
            var columns = new ProgressColumn[]
            {
                new TaskNameColumn(),
                new ProgressBarColumn { CompletedStyle = Color.Olive },
                new PagesDownloadedColumn(),
                new SpinnerColumn(),
                new TaskStatusColumn()
            };
            return AnsiConsole.Progress().Columns(columns);
        }

        private ProgressTask NewChapterProgressTask(ProgressContext ctx, MangaChapter chapter)
        {
            return ctx.AddTask($"Том {chapter.Volume}. Розділ {chapter.Chapter}:", maxValue: double.NaN);
        }

        #endregion

        #region STRINGS

        private string ReadableExceptionText(Exception e)
        {
#if DEBUG
            return $"\n[white]{e.GetType().Name}:[/] [red]{e.Message.EscapeMarkup()}[/]\n[dim]{e.StackTrace}[/]\n";
#else
            return $"\n[white]{e.GetType().Name}:[/] [red]{e.Message.EscapeMarkup()}[/]\n";
#endif
        }

        private string EXCEPTION_AS_REASON(Exception? e)
        {
            return e is null ? " невідома\n" : $"\n{ReadableExceptionText(e)}";
        }

        private string N_CHAPTERS_OF_THIS_MANGA(int count, string? title)
        {
            return title is null
                ? $"[blue]{count} розділ{Ending_UKR(count)}[/]:"
                : $"[blue]{count} розділ{Ending_UKR(count)}[/] манґи [yellow]\"{title.EscapeMarkup()}\"[/]:";
        }
        
        private string DOWNLOAD_START(string path)
        {
            var dir = MakeDirectory ? $"теки [yellow]\"[link]{path.EscapeMarkup()}[/]\"[/]" : "поточної теки";
            return $"Розпочинаю завантаження до {dir}.";
        }

        private string Ending_UKR(int n)
        {
            n = n % 100;
            if (n      is >= 5 and <= 20) return "ів";
            if (n % 10 == 1)              return "";
            if (n % 10 is >= 2 and <=  4) return "и";

            return "ів";
        }

        #endregion

        #region PATH

        private string GetRootDirectory(string title)
        {
            return MakeDirectory 
                ? Directory.CreateDirectory(RemoveIllegalChars(title)).FullName 
                : Environment.CurrentDirectory;
        }

        private string VolumeDirectoryName(float n) => $"Том {n}";

        private string ChapterDirectoryName(MangaChapter chapter)
        {
            var name = chapter.Title == IMangaService.UNTITLED
                ? $"Розділ {chapter.Chapter}"
                : $"Розділ {chapter.Chapter} - {chapter.Title}";

            return RemoveIllegalChars(name);
        }

        private string CbzChapterName(string title, MangaChapter chapter)
        {
            return $"{RemoveIllegalChars(title)} - Том {chapter.Volume}. Розділ {chapter.Chapter}.cbz";
        }

        private string CbzVolumeName(string title, MangaChapter chapter)
        {
            return $"{RemoveIllegalChars(title)} - Том {chapter.Volume}.cbz";
        }

        private string CbzFileName(string title, MangaChapter chapter)
        {
            return Chapterize ? CbzChapterName(title, chapter) : CbzVolumeName(title, chapter);
        }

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
            if (DirectoryIsEmpty(path)) Directory.Delete(path);
        }

        private static bool DirectoryIsEmpty(string path)
            => Directory.EnumerateFileSystemEntries(path).Any() == false;

        #endregion
    }
}