namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;

internal interface IGitHubApi
{
    GitHubReply Send(string method, string path, JsonObject? body = null);
}
