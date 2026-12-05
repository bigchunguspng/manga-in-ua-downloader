global using static MiUD.MiU.MiU;

using System.CommandLine.Builder;
using System.CommandLine.Parsing;
using MiUD.CLI.Commands;
using MiUD.CLI.ConsoleExtensions;
using MiUD.CLI.MangaRequestHandlers;

var requestHandlers = new List<IMangaRequestHandler> { new MangaInUaHandler() };
var handler = new RootCommandHandler(requestHandlers);
var command = RootCommandBuilder.Build(handler);
var parser  = new CommandLineBuilder(command)
    .UseLocalizationResources(Localization.Instance)
    .UseVersion("-!", "--version")
    .UseHelp   ("-?", "--help")
    .UseSuggestDirective()
    .RegisterWithDotnetSuggest()
    .UseParseErrorReporting()
    .UseExceptionHandler()
    .CancelOnProcessTermination()
    .UseHelpBuilder(_ => CliConfigDumpster.HelpBuilder).Build();

return await parser.InvokeAsync(args);
