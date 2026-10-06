using Newtonsoft.Json;

namespace KindeAuth.Net48.Web.Services.Kinde.Dto
{
    public class TokenResponse
    {
        [JsonProperty("access_token")]
        public string AccessToken { get; set; }

        [JsonProperty("token_type")]
        public string TokenType { get; set; }

        [JsonProperty("expires_in")]
        public double? ExpiresIn { get; set; }
    }
}