namespace EcommerceAPI.DTOs.Products;

public class ProductImageSasDto
{
    public int ProductId { get; set; }
    public string BlobName { get; set; } = string.Empty;
    public string SasUrl { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
}
