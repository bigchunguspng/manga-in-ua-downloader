using MangaInUaDownloader.Utils;

namespace MangaInUaDownloader.Model
{
    public record MangaDownloadOptions(RangeF Chapters, RangeF Volumes, string? Translator, bool DownloadOthers)
    {
        public bool ChapterNumberIsSatisfying
            (MangaChapter c) =>
            Volumes .Contains(c.Volume)
         && Chapters.Contains(c.Chapter);
    }
}