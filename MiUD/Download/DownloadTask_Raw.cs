using MiUD.CLI.ConsoleExtensions;
using Spectre.Console;

namespace MiUD.Download
{
    /// Downloads all chapter's pages to a specified location in a raw format.
    public class DownloadTask_Raw : DownloadTask
    {
        private static readonly HttpClient _client = new();

        public override async Task Run(ProgressTask progress)
        {
            progress.MaxValue = Links.Count;
            progress.StartTask();
            progress.SetStatus("[olive]Downloading...[/]");
            Location = Directory.CreateDirectory(Location).FullName;

            foreach (var link in Links)
            {
                var number = Chapterize ? PageNumber() : ChapterPageNumber();
                var output = Path.Combine(RelativePath(), $"{number}{Path.GetExtension(link)}");

                await using var stream = await _client.GetStreamAsync(link);
                await using var fs = new FileStream(output, FileMode.Create);
                await stream.CopyToAsync(fs);

                progress.Increment(1);
            }
            progress.SetStatus("[green]Done ✓[/]");
        }

        private string RelativePath() => Path.GetRelativePath(Environment.CurrentDirectory, Location);

        private int page;

        private string ChapterPageNumber() => $"{Chapter} - {(++page).ToString().PadLeft(3, '0')}";
        private string        PageNumber() =>                (++page).ToString().PadLeft(2, '0');
    }
}