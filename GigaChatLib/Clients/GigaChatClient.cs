using Lib.Clients.Chat;
using Lib.Clients.Files;
using Lib.Clients.Models;
using Lib.Clients.Monitoring;

namespace Lib.Clients
{
    public class GigaChatClient : IGigaChatClient
    {
        public IChatClient Chat { get; }
        public IFilesClient Files { get; }
        public IModelsClient Models { get; }
        public IMonitoringClient Monitoring { get; }

        public GigaChatClient(
            IChatClient chatClient,
            IFilesClient filesClient,
            IModelsClient modelsClient,
            IMonitoringClient monitoringClient)
        {
            Chat = chatClient;
            Files = filesClient;
            Models = modelsClient;
            Monitoring = monitoringClient;
        }
    }
}