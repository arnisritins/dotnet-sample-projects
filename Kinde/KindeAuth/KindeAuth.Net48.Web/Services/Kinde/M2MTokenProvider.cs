using System;
using System.Collections.Generic;
using System.Configuration;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using KindeAuth.Net48.Web.Services.Kinde.Dto;
using Newtonsoft.Json;

namespace KindeAuth.Net48.Web.Services
{
    public static class M2MTokenProvider
    {
        private static string _authority;

        private static string _clientId;

        private static string _clientSecret;

        private static string _audience;

        private static string _scope;

        private static string _tokenUrl;

        private static string _accessToken;

        private static DateTimeOffset _expiresUtc = DateTimeOffset.MinValue;

        private static readonly HttpClient Http = new HttpClient();

        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);


        static M2MTokenProvider()
        {
            _authority = ConfigurationManager.AppSettings["Kinde:Authority"];
            _clientId = ConfigurationManager.AppSettings["Kinde:M2M:ClientId"];
            _clientSecret = ConfigurationManager.AppSettings["Kinde:M2M:ClientSecret"];
            _audience = ConfigurationManager.AppSettings["Kinde:M2M:ApiUrl"];
            _scope = ConfigurationManager.AppSettings["Kinde:M2M:Scope"];

            if (string.IsNullOrWhiteSpace(_authority) || 
                string.IsNullOrWhiteSpace(_clientId) ||
                string.IsNullOrWhiteSpace(_clientSecret) ||
                string.IsNullOrWhiteSpace(_audience))
            {
                throw new InvalidOperationException("Missing required Kinde environment variables.");
            }

            _tokenUrl = $"{_authority}/oauth2/token";
        }

        public static async Task<string> GetAccessTokenAsync()
        {
            if (HasValidToken())
            {
                return _accessToken;
            }

            await Gate.WaitAsync();

            try
            {
                if (HasValidToken())
                {
                    return _accessToken;
                }

                var form = PrepareParams();

                using (var content = new FormUrlEncodedContent(form))
                using (var response = await Http.PostAsync(_tokenUrl, content))
                {
                    var json = await response.Content.ReadAsStringAsync();

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new InvalidOperationException($"Kinde token request failed. {response.StatusCode}");
                    }

                    TokenResponse data = null;

                    try
                    {
                        data = JsonConvert
                            .DeserializeObject<TokenResponse>(json);
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException($"Failed to parse response: {ex.Message}", ex);
                    }

                    if (data == null 
                        || string.IsNullOrWhiteSpace(data.AccessToken) 
                        || (!data.ExpiresIn.HasValue || data.ExpiresIn <= 0))
                    {
                        throw new InvalidOperationException($"Unexpected token response: {json}");
                    }

                    _accessToken = data.AccessToken;

                    _expiresUtc = DateTimeOffset.UtcNow
                        .AddSeconds(Convert.ToDouble(data.ExpiresIn.Value));

                    return _accessToken;
                }
            }
            finally
            {
                Gate.Release();
            }
        }

        private static List<KeyValuePair<string, string>> PrepareParams()
        {
            var parameters = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("grant_type", "client_credentials"),
                new KeyValuePair<string, string>("client_id", _clientId),
                new KeyValuePair<string, string>("client_secret", _clientSecret),
                new KeyValuePair<string, string>("audience", _audience),
            };

            if (!string.IsNullOrWhiteSpace(_scope))
            {
                parameters.Add(new KeyValuePair<string, string>("scope", _scope));
            }

            return parameters;
        }

        private static bool HasValidToken()
        {
            return !string.IsNullOrEmpty(_accessToken) 
                && DateTimeOffset.UtcNow < _expiresUtc.AddSeconds(-60);
        }
    }
}
