using System.Text.Json;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
internal static class JsonTestHelper
{
    public static JsonElement CreateJsonElement(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);

        return document.RootElement.Clone();
    }
}
