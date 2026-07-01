using Lib.Dtos.Monitoring;

namespace Lib.Clients.Monitoring
{
    public interface IMonitoringClient
    {
        Task<BalanceResponse> GetBalanceAsync();
    }
}