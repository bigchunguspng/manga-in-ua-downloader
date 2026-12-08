using System.CommandLine.Invocation;
using System.Text;
using MiUD.CLI.Console;
using MiUD.CLI.Spectre;
using MiUD.MiU;
using MiUD.Tools;
using Spectre.Console;
using TextCopy;

namespace MiUD.CLI.Commands;

public partial class Handler_MiU
{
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
            AnsiConsole.MarkupLine(e.ReadableText());

            return -1;
        }
    }

    private async Task SearchInternalAsync(InvocationContext context)
    {
        AnsiConsole.MarkupLine("Виконую команду [yellow][[пошук манґи]][/]");

        var result = context.ParseResult;
        var query  = result.GetValueForArgument(Builder_Root.Arg_URL);

        var pages = new List<List<MangaDetails>>();
        var total        = 0;
        var page         = 1;
        var pages_loaded = 0;
        var pages_total  = 1;
        var picked_next  = false;
        int pad_num  = 1,
            pad_id   = 1,
            pad_type = 2,
            pad_year = 2,
            pad_ch   = 2,
            pad_st   = 2;

        var nothing = new MangaDetails { Num =  0, Name = "[dim]НІЧОГО[/]\n" };
        var cancel  = new MangaDetails { Num = -1 };
        var go_next = new MangaDetails { Num = -2, Name = "[dim]НАСТУПНА"  + " СТОРІНКА[/]\n" };
        var go_prev = new MangaDetails { Num = -3, Name = "[dim]ПОПЕРЕДНЯ" + " СТОРІНКА[/]\n" };

        REPEAT:

        var load_page = page > pages_loaded;
        if (load_page)
        {
            // make API call

            MangaSearchResponse response = null!;

            await AnsiConsole.Status().StartAsync("...", async ctx =>
            {
                ctx.SetStatus("Пошук...", STATUS_COLOR);
                response = await _client.Search(query, page);
                pages_loaded = page;
            });

            // handle 0 items results

            _ = total = response.Total;
            if (total == 0)
            {
                AnsiConsole.MarkupLine("\n[yellow]Нічого не знайдено.[/]\n");
                return;
            }

            // fix data

            var page_start_number = page == 1
                ? 1
                : 1 + pages[^1][^1].Num;
            for (var i = 0; i < response.Items.Count; i++)
            {
                var item = response.Items[i];
                item.Num = page_start_number + i;
                item.Ch  = item.Ch.Replace(',', '.');
                if (item.Type.IsNull_OrWhiteSpace()) item.Type = "--";
                if (item.Year.IsNull_OrWhiteSpace()) item.Year = "--";
                if (item.Ch  .IsNull_OrWhiteSpace()) item.Ch   = "--";
                if (item.St  .IsNull_OrWhiteSpace()) item.St   = "--";
            }

            pages.Add    (response.Items);
            pages_total = response.Pages;
        }

        if (pages_loaded == 1)
            AnsiConsole.MarkupLine($"\nЗа вашим запитом знайдено [blue]{total}[/] результат{Ending_UKR(total)}:");

        var items = pages[page - 1];

        pad_num  = Math.Max(pad_num , items.Max(x => x. Num_Digits));
        pad_id   = Math.Max(pad_id,   items.Max(x => x.  Id_Digits));
        pad_type = Math.Max(pad_type, items.Max(x => x.Type.Length));
        pad_year = Math.Max(pad_year, items.Max(x => x.Year.Length));
        pad_ch   = Math.Max(pad_ch  , items.Max(x => x.Ch  .Length));
        pad_st   = Math.Max(pad_st  , items.Max(x => x.St  .Length));

        // handle 1 item response

        if (total == 1)
        {
            var item = items[0];
            AnsiConsole.MarkupLine("");
            AnsiConsole.Markup("  ");
            AnsiConsole.MarkupLine(GetMangaDetailsCard(item));
            await SendLink(item);
            return;
        }

        // display selection prompt

        var selection_title =
            "\n[yellow]Оберіть те, що вас цікавить:[/]"
          + "\n[dim]↓↑ - навігація, ENTER - обрати, ESC - вихід.[/]"
          + (total > items.Count
                ? $"\n[dim]Сторінка {page} з {pages_total}.[/]"
                : "");
        var selection = new SelectionPrompt<MangaDetails>
        {
            Title           = selection_title,
            PageSize        = 10,
            MoreChoicesText = "[dim]Прокрутіть вниз, щоб побачити більше варіантів.[/]",
            CancelResult    = () => cancel,
            Converter       = GetMangaDetailsCard,
        };

        var has_prev = page > 1;
        var has_next = page < pages_total;
        var middle   = pages_loaded > page;
        var choices  = new List<MangaDetails>();
        if (has_prev)           choices.Add(go_prev);
        if (has_next && middle) choices.Add(go_next);
        if (choices.Count > 0)
        {
            if (picked_next) choices.Reverse();
            // ^ show last commited action first
        }
        choices              .AddRange(items);
        choices              .Add     (nothing);
        if (has_next) choices.Add     (go_next);

        selection.AddChoices(choices);

        // handle choice

        var      choice = AnsiConsole.Prompt(selection);
        if      (choice == cancel)  FinalizeSelection("\n[yellow]Операцію скасовано.[/]\n");
        else if (choice == nothing) FinalizeSelection("\n[yellow]Розумію...[/]\n");
        else if (choice == go_prev)
        {
            picked_next = false;
            page--;
            goto REPEAT;
        }
        else if (choice == go_next)
        {
            picked_next = true;
            page++;
            goto REPEAT;
        }
        else
        {
            FinalizeSelection();
            await SendLink(choice);
        }

        return;

        // SEARCH / LOCAL

        string GetMangaDetailsCard(MangaDetails item)
        {
            var width = ConsoleHelpers.GetTerminalWidth();
            var wrap = width <= 26 + pad_num + pad_type + pad_year + pad_ch + pad_st;

            if (item.Num < 1) return new string(' ', 2 + pad_num) + item.Name + (wrap ? "\n" : null);

            var name_len = width - 7 - pad_num - pad_id - (item.Adult ? 6 : 0) - (item.Lic ? 5 : 0);
            //                     ^ 1 extra char for weird symbols
            var show_name = item.Name.Length > name_len
                ? item.Name.CenterEllipsis    (name_len)
                : item.Name;

            var  lic_len = width - 7 - pad_num - pad_id - (item.Adult ? 6 : 0) - show_name.Length;

            var st_color = GetTranslationStateStyle(item.St);
            var sb = new StringBuilder()
                .Append(' ', pad_num  - item.Num_Digits)
                .Append($"{item.Num}. ")
                .Append($"[white]{show_name.EscapeMarkup()}[/]");
            if (item.Lic    ) sb.Append($" [mediumpurple]({GetLicLabel()})[/]");
            if (item.Adult  ) sb.Append( " [red1](18+)[/]");
            if (item.Num > 0) sb.Append($" [dim]#{item.Id}[/]");
            sb
                .Append('\n').Append(' ', pad_num + 4)
                .Append($"[dim]{item.Type}, [/]")
                .Append(' ', pad_type - item.Type.Length);
            if (wrap)
                sb
                    .Append($"[dim]{item.Year}[/]")
                    .Append('\n').Append(' ', pad_num + 4)
                    .Append($"[dim]Переклад: [/][{st_color}]{item.St}, [/]")
                    .Append(' ', pad_st   - item.St  .Length)
                    .Append(' ', pad_ch   - item.Ch  .Length)
                    .Append($"[blue]{item.Ch}[/][dim] розд.[/]")
                    ;
            else
                sb  .Append($"[dim]{item.Year}, [/]")
                    .Append(' ', pad_year - item.Year.Length)
                    .Append(' ', pad_ch   - item.Ch  .Length)
                    .Append($"[blue]{item.Ch}[/][dim] розд., [/]")
                    .Append($"[dim]переклад: [/][{st_color}]{item.St.ToLower()}[/]");

            return sb.ToString();

            string GetLicLabel
                () => lic_len <  6 ? "Л."
                :     lic_len < 14 ? "ЛІЦ." : "ЛІЦЕНЗОВАНО";
        }

        void FinalizeSelection(string? message = null)
        {
            var i = choices.IndexOf(choice);
            var window = i < choices.Count - 4
                ? choices.Skip(i - 5).Take    (10)
                : choices            .TakeLast(10);

            AnsiConsole.MarkupLine(selection_title);
            AnsiConsole.MarkupLine("");

            foreach (var item in window)
            {
                AnsiConsole.Markup(item.Num == choice.Num ? "> " : "  ");
                AnsiConsole.MarkupLine(GetMangaDetailsCard(item));
            }

            if (message != null)
                AnsiConsole.MarkupLine(message);
        }

        async Task SendLink(MangaDetails item)
        {
            var copy_failed = false;
            var copy = result.GetValueForOption(Builder_Root.Op_PrintUrl) == false;
            var cpId = result.GetValueForOption(Builder_Root.Op_PrintNum);

            var text  = cpId ? item.Id.ToString() : item.GetAbsURL();
            var thing = cpId ? "Номер" : "Посилання";
            if (copy)
            {
                try
                {
                    await ClipboardService.SetTextAsync(text);
                    AnsiConsole.MarkupLine($"\n[yellow]{thing} скопійовано до буферу обміну![/]\n");
                }
                catch
                {
                    AnsiConsole.MarkupLine($"\n[dim]Не вдалося скопіювати {thing.ToLower()}.[/]");
                    copy_failed = true;
                }
            }

            if (!copy || copy_failed)
            {
                var key = cpId
                    ?             $" {text.EscapeMarkup()}\n"
                    : $"\n[deeppink3]{text.EscapeMarkup()}[/]\n";
                AnsiConsole.MarkupLine($"\n[yellow]{thing}:[/]{key}");
            }
        }
    }
}