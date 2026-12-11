using Newtonsoft.Json;

namespace FortyFingers.Impersonator.Services
{
    public class UserSummary
    {
        [JsonProperty("userId")]
        public int UserId { get; set; }

        [JsonProperty("username")]
        public string Username { get; set; }

        [JsonProperty("displayName")]
        public string DisplayName { get; set; }
    }

    public class ImpersonationState
    {
        [JsonProperty("currentUser")]
        public UserSummary CurrentUser { get; set; }

        [JsonProperty("originalUser")]
        public UserSummary OriginalUser { get; set; }

        [JsonProperty("isImpersonating")]
        public bool IsImpersonating { get; set; }
    }

    public class SwitchRequest
    {
        [JsonProperty("userId")]
        public int? UserId { get; set; }

        [JsonProperty("userName")]
        public string UserName { get; set; }

        [JsonProperty("anonymous")]
        public bool Anonymous { get; set; }
    }

    public class ApiMessage
    {
        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("ok")]
        public bool Ok { get; set; }
    }
}
