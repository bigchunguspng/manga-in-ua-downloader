using System.IO.Compression;
using MiUD.CLI.ConsoleExtensions;
using Spectre.Console;

namespace MiUD.Download
{
    /// Downloads all chapter's pages and adds them to a specified cbz-archive.
    public class CbzDownloadTask(string filename, string root_directory) : RawDownloadTask
    {
        public override async Task Run(ProgressTask progress)
        {
            await base.Run(progress);

            progress.SetStatus("[olive]Archiving...[/]");

            var pattern = Chapterize ? "*.*" : $"{Chapter} - *.*";
            var pages = Directory.GetFiles(Location, pattern);
            var archive = Path.Combine(root_directory, filename);

            await AddPagesToArchive(pages, archive);

            progress.SetStatus("[olive]Cleaning...[/]");
            foreach (var page in pages) File.Delete(page);

            progress.SetStatus("[green]Done ✓✓[/]");
        }

        private static async Task AddPagesToArchive(string[] pages, string archive)
        {
            try
            {
                using var zip = ZipFile.Open(archive, ZipArchiveMode.Update);
                var skip = zip.Entries.Select(x => x.Name).ToList();
                foreach (var page in pages)
                {
                    var name = Path.GetFileName(page);
                    if (skip.Contains(name)) continue;

                    zip.CreateEntryFromFile(page, name);
                }
            }
            catch // archive can be used by another process >> try later
            {
                await Task.Delay(Random.Shared.Next(750, 1250));
                await AddPagesToArchive(pages, archive);
            }
        }
    }
}