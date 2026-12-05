global using static MiUD.MiU.Literals;

using System.CommandLine.Builder;
using System.CommandLine.Parsing;
using MiUD.CLI.Commands;
using MiUD.CLI.Console;

var mangaHandlers = new List<IMangaResourceHandler> { new Handler_MiU() };
var handler = new RootCommandHandler(mangaHandlers);
var command =     RootCommandBuilder.Build(handler);

var parser  = new CommandLineBuilder(command)
    .UseLocalizationResources(Localization.Instance)
    .UseVersion("-!", "--version")
    .UseHelp   ("-?", "--help")
    .UseSuggestDirective()
    .RegisterWithDotnetSuggest()
    .UseParseErrorReporting()
    .UseExceptionHandler()
    .CancelOnProcessTermination()
    .UseHelpBuilder(_ => CustomHelpBuilder.Instance).Build();

return await parser.InvokeAsync(args);
