using Lib.Dtos.Models;

namespace Lib.Clients.Models
{
    public interface IModelsClient
    {
        Task<ModelsListResponse> GetModelsAsync();
    }
}