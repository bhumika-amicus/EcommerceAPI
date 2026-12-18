namespace EcommerceAPI.Common.Options;

public class AzureStorageOptions
{
    public const string SectionName = "AzureStorage";

    public string ServiceUri { get; set; } = string.Empty;
    public string ContainerName { get; set; } = "product-images";
    public int SasExpiryMinutes { get; set; } = 15;
}
