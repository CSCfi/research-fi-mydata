using System;

namespace api.Models;

public sealed class OpenAiChatSettings(Uri endpoint, string modelName)
{
    public Uri Endpoint { get; } = endpoint;
    public string ModelName { get; } = modelName;
}
