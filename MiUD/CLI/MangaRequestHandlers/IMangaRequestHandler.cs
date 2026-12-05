using System.CommandLine.Invocation;

namespace MiUD.CLI.MangaRequestHandlers;

public interface IMangaRequestHandler : ICommandHandler
{
    string MANGA_WEBSITE { get; }

    bool CanHandleThis(string url);

    Task<int> SearchAsync(InvocationContext context);
}