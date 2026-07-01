using Lib.Enums;
using System.Net.Http;

namespace Lib.Dtos.Auth
{
    public class TokenRequest
    {
        public ApiScope Scope { get; set; }

        public FormUrlEncodedContent ToFormContent()
        {
            var dict = new Dictionary<string, string>
            {
                { "scope", Scope.ToString() }
            };
            return new FormUrlEncodedContent(dict);
        }
    }
}