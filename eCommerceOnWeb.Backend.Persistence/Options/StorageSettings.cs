namespace eCommerceOnWeb.Backend.Persistence.Options;
public sealed class StorageSettings
{
    public const string SectionName = "StorageSettings";

    public string ServiceUrl { get; init; } = null!;
    public string Region { get; init; } = "garage";
    public string BucketName { get; init; } = null!;
    public string AccessKey { get; init; } = null!;
    public string SecretKey { get; init; } = null!;
    public string PublicBaseUrl { get; init; } = null!;
}
