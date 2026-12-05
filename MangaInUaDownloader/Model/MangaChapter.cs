namespace MangaInUaDownloader.Model
{
    public class MangaChapter
    {
        public float  Volume;
        public float  Chapter;
        public string Title      = null!;
        public string URL        = null!;
        public string Translator = null!;
        public bool   IsAlt;

        public bool   IsMainTranslation => !IsAlt;
    }

    public record MangaChapterNumber(float Volume, float Chapter);
}