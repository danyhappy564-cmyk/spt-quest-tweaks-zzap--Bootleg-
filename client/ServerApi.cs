using System.Text.Json.Nodes;
using SPTushonka.Common.Http;

namespace QuestTweaksLive
{
    /// <summary>The server mod's live-settings routes. SPT's own request handler knows the server address and the session.</summary>
    internal static class ServerApi
    {
        public const string GetRoute = "/sgtlaggy-questtweaks/settings/get";
        public const string SetRoute = "/sgtlaggy-questtweaks/settings/set";
        public const string TagsRoute = "/sgtlaggy-questtweaks/tags";

        public static JsonObject Post(string route, string body) =>
            JsonNode.Parse(RequestHandler.PostJson(route, body ?? "{}")) as JsonObject ?? new JsonObject();
    }
}
