using System.CommandLine.Invocation;

namespace MiUD.CLI.MangaRequestHandlers;

public interface IMangaRequestHandler : ICommandHandler
{
    string Supported_URL { get; }

    bool CanHandleThis(string url);

    Task<int> SearchAsync(InvocationContext context);
}