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
            pad_type = 2,
            pad_year = 2,
            pad_ch   = 2;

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
                item.St  = item.St.ToLower();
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

        pad_num  = Math.Max(pad_num , items.Max(x => x.Num_Digits ));
        pad_type = Math.Max(pad_type, items.Max(x => x.Type.Length));
        pad_year = Math.Max(pad_year, items.Max(x => x.Year.Length));
        pad_ch   = Math.Max(pad_ch  , items.Max(x => x.Ch  .Length));

        // handle 1 item response

        if (total == 1)
        {
            var item = items[0];
            AnsiConsole.MarkupLine("");
            AnsiConsole.Markup("  ");
            AnsiConsole.MarkupLine(GetMangaDetailsCard(item));
            await SendLink(item.Url);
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
            await SendLink(choice.GetAbsURL());
        }

        return;

        // SEARCH / LOCAL

        string GetMangaDetailsCard(MangaDetails item)
        {
            if (item.Num < 1) return new string(' ', 2 + pad_num) + item.Name;

            var st_color = GetTranslationStateStyle(item.St);
            var sb = new StringBuilder()
                .Append(' ', pad_num  - item.Num_Digits)
                .Append($"{item.Num}. ")
                .Append($"[white]{item.Name.EscapeMarkup()}[/]");
            if (item.Lic    ) sb.Append( " [mediumpurple](ЛІЦЕНЗОВАНО)[/]");
            if (item.Adult  ) sb.Append( " [red1](18+)[/]");
            if (item.Num > 0) sb.Append($" [dim]#{item.Id}[/]");
            sb
                .Append('\n').Append(' ', pad_num + 4)
                .Append($"[dim]{item.Type}, [/]")
                .Append(' ', pad_type - item.Type.Length)
                .Append($"[dim]{item.Year}, [/]")
                .Append(' ', pad_year - item.Year.Length)
                .Append(' ', pad_ch   - item.Ch  .Length)
                .Append($"[blue]{item.Ch}[/][dim] розд., [/]")
                .Append($"[dim]переклад: [/][{st_color}]{item.St}[/]");
            return sb.ToString();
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

        async Task SendLink(string url)
        {
            var copy_failed = false;
            var copy = result.GetValueForOption(Builder_Root.Op_PrintUrl) == false;
            if (copy)
            {
                try
                {
                    await ClipboardService.SetTextAsync(url);
                    AnsiConsole.MarkupLine("\n[yellow]Посилання скопійовано до буферу обміну![/]\n");
                }
                catch
                {
                    AnsiConsole.MarkupLine("\n[dim]Не вдалося скопіювати посилання.[/]");
                    copy_failed = true;
                }
            }

            if (!copy || copy_failed)
                AnsiConsole.MarkupLine($"\n[yellow]Посилання:[/]\n[deeppink3]{url.EscapeMarkup()}[/]\n");
        }
    }
}