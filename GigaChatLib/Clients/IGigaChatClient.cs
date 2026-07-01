using Lib.Clients.Chat;
using Lib.Clients.Files;
using Lib.Clients.Models;
using Lib.Clients.Monitoring;

namespace Lib.Clients
{
    public interface IGigaChatClient
    {
        IChatClient Chat { get; }
        IFilesClient Files { get; }
        IModelsClient Models { get; }
        IMonitoringClient Monitoring { get; }
    }
}