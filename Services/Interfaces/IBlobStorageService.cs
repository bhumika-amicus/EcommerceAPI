using EcommerceAPI.DTOs.Products;
using Microsoft.AspNetCore.Http;

namespace EcommerceAPI.Services;

public interface IBlobStorageService
{
    Task<string> UploadProductImageAsync(int productId, IFormFile file, CancellationToken cancellationToken = default);
    Task<ProductImageSasDto?> GetProductImageSasUrlAsync(int productId, CancellationToken cancellationToken = default);
}
