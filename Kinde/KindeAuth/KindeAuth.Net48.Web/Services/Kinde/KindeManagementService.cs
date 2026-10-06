using Newtonsoft.Json;
using System.Collections.Generic;
using System.Configuration;
using System.Net.Http;
using System.Threading.Tasks;
using KindeAuth.Net48.Web.Services.Kinde.Dto;

namespace KindeAuth.Net48.Web.Services.Kinde
{
    public static class KindeManagementService
    {
        private static readonly string url;

        static KindeManagementService()
        {
            url = ConfigurationManager.AppSettings["Kinde:M2M:ApiUrl"];
        }

        /// <summary>
        /// Get list Kinde users
        /// </summary>
        public static async Task<List<UsersResponse.User>> GetUsersAsync()
        {
            var token = await M2MTokenProvider
                .GetAccessTokenAsync();

            using (var httpClient = new HttpClient())
            {
                httpClient.DefaultRequestHeaders
                    .Add("Authorization", $"Bearer {token}");

                var response = await httpClient
                    .GetAsync($"{url}/v1/users");

                var json = await response.Content.ReadAsStringAsync();

                var data = JsonConvert
                    .DeserializeObject<UsersResponse>(json);

                return data.Users;
            }
        }
    }
}
