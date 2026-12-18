using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using EcommerceAPI.Common.Options;
using EcommerceAPI.DTOs.Products;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace EcommerceAPI.Services;

public class BlobStorageService : IBlobStorageService
{
    private readonly BlobServiceClient _blobServiceClient;
    private readonly AzureStorageOptions _options;

    public BlobStorageService(IOptions<AzureStorageOptions> options, IHostEnvironment environment)
    {
        _options = options.Value;

        var credentialOptions = new DefaultAzureCredentialOptions();
        if (environment.IsDevelopment())
        {
            // Locally there is no Azure IMDS (169.254.169.254); skipping it avoids retries/timeouts
            // and allows browser sign-in with your Microsoft account when CLI/VS tokens aren't present.
            credentialOptions.ExcludeManagedIdentityCredential = true;
            credentialOptions.ExcludeInteractiveBrowserCredential = false;
        }

        _blobServiceClient = new BlobServiceClient(
            new Uri(_options.ServiceUri),
            new DefaultAzureCredential(credentialOptions));
    }

    public async Task<string> UploadProductImageAsync(int productId, IFormFile file, CancellationToken cancellationToken = default)
    {
        var containerClient = _blobServiceClient.GetBlobContainerClient(_options.ContainerName);
        var prefix = $"product-{productId}.";

        await foreach (var existingBlob in containerClient.GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix, cancellationToken))
        {
            await containerClient.DeleteBlobIfExistsAsync(existingBlob.Name, cancellationToken: cancellationToken);
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var blobName = $"product-{productId}{extension}";
        var blobClient = containerClient.GetBlobClient(blobName);

        var contentType = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };

        await using var stream = file.OpenReadStream();
        await blobClient.UploadAsync(
            stream,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
            },
            cancellationToken);

        return blobName;
    }

    public async Task<ProductImageSasDto?> GetProductImageSasUrlAsync(int productId, CancellationToken cancellationToken = default)
    {
        var containerClient = _blobServiceClient.GetBlobContainerClient(_options.ContainerName);
        var prefix = $"product-{productId}.";

        string? blobName = null;
        await foreach (var blobItem in containerClient.GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix, cancellationToken))
        {
            blobName = blobItem.Name;
            break;
        }

        if (string.IsNullOrEmpty(blobName))
        {
            return null;
        }

        var blobClient = containerClient.GetBlobClient(blobName);

        // Include a 5-minute start buffer for clock skew between local machine and Azure.
        var startsOn = DateTimeOffset.UtcNow.AddMinutes(-5);
        var expiresOn = DateTimeOffset.UtcNow.AddMinutes(_options.SasExpiryMinutes);

        var userDelegationKey = (await _blobServiceClient.GetUserDelegationKeyAsync(
            startsOn,
            expiresOn,
            cancellationToken)).Value;

        var sasBuilder = new BlobSasBuilder
        {
            BlobContainerName = containerClient.Name,
            BlobName = blobClient.Name,
            Resource = "b",
            StartsOn = startsOn,
            ExpiresOn = expiresOn
        };
        sasBuilder.SetPermissions(BlobSasPermissions.Read);

        var sasQuery = sasBuilder
            .ToSasQueryParameters(userDelegationKey, _blobServiceClient.AccountName)
            .ToString();

        var sasUriBuilder = new UriBuilder(blobClient.Uri)
        {
            Query = sasQuery
        };

        return new ProductImageSasDto
        {
            ProductId = productId,
            BlobName = blobName,
            SasUrl = sasUriBuilder.Uri.ToString(),
            ExpiresAtUtc = expiresOn
        };
    }
}
