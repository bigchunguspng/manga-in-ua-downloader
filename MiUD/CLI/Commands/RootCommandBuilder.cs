using System.CommandLine;
using System.CommandLine.Invocation;
using MiUD.CLI.Console;
using MiUD.MiU;

namespace MiUD.CLI.Commands;

public static class RootCommandBuilder
{
    private const string 
        _chapter = "розділ",
        _volume  = "том",
        _nick    = "нік",
        _name    = "назва",
        _seconds = "секунд",
        _query   = "пошуковий запит";

    private static readonly Command          Cmd_Root = new("MiUD");
    public  static readonly Argument<string> Arg_URL  = new("URL");

    public static readonly Option<float>  Op_Chapter          = new(["-c",       "--chapter"], _ => float.MinValue);
    public static readonly Option<float>  Op_ChapterFrom      = new(["-fc", "--from-chapter"], _ => float.MinValue);
    public static readonly Option<float>  Op_ChapterTo        = new(["-tc",   "--to-chapter"], _ => float.MaxValue);

    public static readonly Option<float>  Op_Volume           = new(["-v",       "--volume"],  _ => float.MinValue);
    public static readonly Option<float>  Op_VolumeFrom       = new(["-fv", "--from-volume"],  _ => float.MinValue);
    public static readonly Option<float>  Op_VolumeTo         = new(["-tv",   "--to-volume"],  _ => float.MaxValue);

    public static readonly Option<string> Op_Title            = new(["-t",  "--title"]);
    public static readonly Option<bool>   Op_Directory        = new(["-d",  "--directory"]);
    public static readonly Option<bool>   Op_Chapterize       = new(["-cp", "--chapterize"]);

    public static readonly Option<bool>   Op_Cbz              = new(["-z",  "--cbz"]);
    public static readonly Option<int>    Op_Wait             = new(["-w",  "--wait"], _ => 0);

    public static readonly Option<string> Op_OnlyTranslator   = new(["-o",  "--only-translator"]);
    public static readonly Option<string> Op_PreferTranslator = new(["-p",  "--prefer-translator"]);

    public static readonly Option<bool>   Op_ListChapters     = new(["-lc", "--list-chapters"]);
    public static readonly Option<bool>   Op_ListSelected     = new(["-ls", "--list-selected"]);

    public static readonly Option<bool>   Op_Search           = new(["-s",  "--search"]);
    public static readonly Option<bool>   Op_PrintUrl         = new(["-u",  "--url"]);

    public static Command Build(ICommandHandler handler)
    {
        Cmd_Root.Description = $"[bold]Ця програма[/] завантажує [yellow]манґу[/] з сайту [deeppink3]{MiU_Client.URL}[/].";
        Arg_URL .Description = "Посилання на [yellow]сторінку манґи чи її розділ[/].";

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

        AddOption(Op_OnlyTranslator,       "Обирає лише розділи з певним перекладом.");
        AddOption(Op_PreferTranslator, "Надає перевагу розділам з певним перекладом.\n");

        AddOption(Op_ListChapters, "Перелічує всі розділи, що є на сайті. "     + "[dim](без завантаження)[/]");
        AddOption(Op_ListSelected, "Перелічує всі розділи, що відповідають запиту. [dim](без завантаження)[/]\n");

        AddOption(Op_Search,   "Здійснює пошук манґи. [dim](URL не потрібен)[/]");
        AddOption(Op_PrintUrl, "Виводить посилання на знайдену манґу в термінал.\n");

        Op_Chapter         .ArgumentHelpName = _chapter;
        Op_ChapterFrom     .ArgumentHelpName = _chapter;
        Op_ChapterTo       .ArgumentHelpName = _chapter;
        Op_Volume          .ArgumentHelpName = _volume;
        Op_VolumeFrom      .ArgumentHelpName = _volume;
        Op_VolumeTo        .ArgumentHelpName = _volume;
        Op_Title           .ArgumentHelpName = _name;
        Op_Wait            .ArgumentHelpName = _seconds;
        Op_OnlyTranslator  .ArgumentHelpName = _nick;
        Op_PreferTranslator.ArgumentHelpName = _nick;
        Op_Search          .ArgumentHelpName = _query;

        var hb = CustomHelpBuilder.Instance;
        hb.HideDefaultValue(Op_Chapter);
        hb.HideDefaultValue(Op_ChapterFrom);
        hb.HideDefaultValue(Op_ChapterTo);
        hb.HideDefaultValue(Op_Volume);
        hb.HideDefaultValue(Op_VolumeFrom);
        hb.HideDefaultValue(Op_VolumeTo);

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