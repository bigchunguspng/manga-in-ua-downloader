using MiUD.Tools;
using Spectre.Console;

namespace MiUD.Download;

public abstract class DownloadTask
{
    protected List<string> Links    = null!;
    protected string       Location = null!;
    protected float        Chapter;
    protected bool         Chapterize;
    protected string?      Translator;

    public DownloadTask Setup
        (List<string> links, string path, float chapter, bool chapterize, string? translator = null)
    {
        Links      = links;
        Location   = path;
        Chapter    = chapter;
        Chapterize = chapterize;
        Translator = translator?.RemoveIllegalChars();

        return this;
    }

    public abstract Task Run(ProgressTask progress);
}