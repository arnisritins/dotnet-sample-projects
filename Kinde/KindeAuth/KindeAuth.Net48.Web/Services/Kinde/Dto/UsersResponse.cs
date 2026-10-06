using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace KindeAuth.Net48.Web.Services.Kinde.Dto
{
    public class UsersResponse
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("users")]
        public List<User> Users { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("next_token")]
        public string NextToken { get; set; }

        public class User
        {
            [JsonProperty("id")]
            public string Id { get; set; }

            [JsonProperty("email")]
            public string Email { get; set; }

            [JsonProperty("picture")]
            public string Picture { get; set; }

            [JsonProperty("username")]
            public string Username { get; set; }

            [JsonProperty("full_name")]
            public string FullName { get; set; }

            [JsonProperty("last_name")]
            public string LastName { get; set; }

            [JsonProperty("created_on")]
            public DateTimeOffset? CreatedOn { get; set; }

            [JsonProperty("first_name")]
            public string FirstName { get; set; }

            [JsonProperty("is_suspended")]
            public bool? IsSuspended { get; set; }

            [JsonProperty("last_signed_in")]
            public DateTimeOffset? LastSignedIn { get; set; }
        }
    }
}
