using Lib.Dtos.Auth;

namespace Lib.Auth
{
    public interface IGigaChatAuthService
    {
        Task<TokenResponse> GetTokenAsync();
    }
}