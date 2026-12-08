using System.CommandLine;
using System.CommandLine.Invocation;
using MiUD.MiU;

namespace MiUD.CLI.Console;

public static class Builder_Root
{
    private const string
        _c       = "chapter",
        _v       = "volume",
        _chapter = "розділ",
        _volume  = "том",
        _nick    = "нік",
        _name    = "назва",
        _seconds = "секунд",
        _query   = "запит";

    private static readonly Command          Cmd_Root = new("MiUD");
    public  static readonly Argument<string> Arg_URL  = new("URL");

    public static readonly Option<float>  Op_Chapter          = new(["-c",       $"--{_c}"], () => float.MinValue);
    public static readonly Option<float>  Op_ChapterFrom      = new(["-fc", $"--from-{_c}"], () => float.MinValue);
    public static readonly Option<float>  Op_ChapterTo        = new(["-tc",   $"--to-{_c}"], () => float.MaxValue);

    public static readonly Option<float>  Op_Volume           = new(["-v",       $"--{_v}"], () => float.MinValue);
    public static readonly Option<float>  Op_VolumeFrom       = new(["-fv", $"--from-{_v}"], () => float.MinValue);
    public static readonly Option<float>  Op_VolumeTo         = new(["-tv",   $"--to-{_v}"], () => float.MaxValue);

    public static readonly Option<string> Op_Title            = new(["-t",  "--title"]);
    public static readonly Option<bool>   Op_Directory        = new(["-d",  "--directory"]);
    public static readonly Option<bool>   Op_Chapterize       = new(["-cp", "--chapterize"]);

    public static readonly Option<bool>   Op_Cbz              = new(["-z",  "--cbz"]);
    public static readonly Option<int>    Op_Wait             = new(["-w",  "--wait"], () => 0);

    public static readonly Option<string> Op_OnlyTranslator   = new(["-o",  "--only-translator"]);
    public static readonly Option<string> Op_PrefTranslator   = new(["-p",  "--pref-translator"]);

    public static readonly Option<bool>   Op_ListChapters     = new(["-lc", "--list-chapters"]);
    public static readonly Option<bool>   Op_ListSelected     = new(["-ls", "--list-selected"]);

    public static readonly Option<bool>   Op_Search           = new(["-s",  "--search"]);
    public static readonly Option<bool>   Op_PrintUrl         = new(["-u",  "--url"]);
    public static readonly Option<bool>   Op_PrintNum         = new(["-i",  "--id"]);

    public static readonly Option<bool>   Op_Debug            = new(["-g",  "--debug"]);
    public static readonly Option<bool>   Op_NoColor          = new(["-n",  "--no-color"]);

    public static Command Build(ICommandHandler handler)
    {
        Cmd_Root.Description = $"[bold]Ця програма[/] завантажує [yellow]манґу[/] з сайту [deeppink3]{MiU_Client.URL}[/].";
        Arg_URL .Description = "Посилання на [yellow]сторінку манґи чи її розділ[/]. [dim](або просто номер)[/]";

        AddOption(Op_Chapter,            "Розділ, що слід завантажити.");
        AddOption(Op_ChapterFrom, "Перший розділ, що слід завантажити.");
        AddOption(Op_ChapterTo, "Останній розділ, що слід завантажити.\n");

        AddOption(Op_Volume,     "Том, розділи якого слід завантажити.");
        AddOption(Op_VolumeFrom,     "Перший том, що слід завантажити.");
        AddOption(Op_VolumeTo,     "Останній том, що слід завантажити.\n");

        AddOption(Op_Title,      "Зберігає тайтл під іншою назвою.");
        AddOption(Op_Directory,  "Завантажує томи манґи до поточної директорії.");
        AddOption(Op_Chapterize, "Зберігає вміст кожного розділу до окремої теки.\n");

        AddOption(Op_Cbz,  "Зберігає манґу у форматі \".cbz\".");
        AddOption(Op_Wait, "Додає затримку перед завантаженням кожного розділу.\n");

        AddOption(Op_OnlyTranslator,     "Обирає лише розділи з певним перекладом.");
        AddOption(Op_PrefTranslator, "Надає перевагу розділам з певним перекладом.\n");

        AddOption(Op_ListChapters, "Перелічує розділи (всі переклади). "    + "[dim](без завантаження)[/]");
        AddOption(Op_ListSelected, "Перелічує розділи (обрані переклади). " + "[dim](без завантаження)[/]\n");

        AddOption(Op_Search,   "Здійснює пошук манґи. [dim](URL не потрібен)[/]");
        AddOption(Op_PrintUrl, "Виводить посилання на знайдену манґу в термінал.");
        AddOption(Op_PrintNum, "Копіює чи виводить номер (id) знайденої манґи.\n");

        AddOption(Op_Debug,    "Більш детальні повідомлення про помилки.");
        AddOption(Op_NoColor,  "Монотонний режим.\n");

        Op_Chapter        .ArgumentHelpName = _chapter;
        Op_ChapterFrom    .ArgumentHelpName = _chapter;
        Op_ChapterTo      .ArgumentHelpName = _chapter;
        Op_Volume         .ArgumentHelpName = _volume;
        Op_VolumeFrom     .ArgumentHelpName = _volume;
        Op_VolumeTo       .ArgumentHelpName = _volume;
        Op_Title          .ArgumentHelpName = _name;
        Op_Wait           .ArgumentHelpName = _seconds;
        Op_OnlyTranslator .ArgumentHelpName = _nick;
        Op_PrefTranslator .ArgumentHelpName = _nick;
        Op_Search         .ArgumentHelpName = _query;

        Op_Debug.SetDefaultValue(
#if DEBUG
            true
#else
            false
#endif
        );

        var hb = Builder_Help.Instance;
        hb.HideDefaultValue(Op_Chapter);
        hb.HideDefaultValue(Op_ChapterFrom);
        hb.HideDefaultValue(Op_ChapterTo);
        hb.HideDefaultValue(Op_Volume);
        hb.HideDefaultValue(Op_VolumeFrom);
        hb.HideDefaultValue(Op_VolumeTo);
        hb.HideDefaultValue(Op_Debug);

        Cmd_Root.AddArgument(Arg_URL);
        Cmd_Root.Handler = handler;

        return Cmd_Root;
    }

    private static void AddOption(Option option, string description)
    {
        option.Description = description;
        Cmd_Root.Add(option);
    }
}