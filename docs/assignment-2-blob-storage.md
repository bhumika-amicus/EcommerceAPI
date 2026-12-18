# Assignment 2: Move Product Image Uploads to Azure Blob Storage

**Branch:** `azure-assignments`

---

## Step 1: Azure Portal Setup

1. **Storage Account (`Standard_LRS`, `StorageV2`):**
   - Default access tier: **`Hot`**
   - Blob anonymous access: **`Disabled`** | Secure transfer (`HTTPS` / `TLS 1.2`): **`Enabled`**
2. **Private Container:**
   - Created container **`product-images`** with **Private (no anonymous access)**.
3. **IAM Role Assignment:**
   - Assigned **`Storage Blob Data Contributor`** on `<STORAGE_ACCOUNT_NAME>` to the user account (includes blob read/write/delete and `generateUserDelegationKey` for User Delegation SAS).
4. **Lifecycle Management Rule (`product-images-lifecycle`):**
   - Scope: all `Block blobs` (`Base blobs`)
   - `Last modified > 30 days` → **Move to Cool storage**
   - `Last modified > 90 days` → **Move to Archive storage**

---

## Step 2: Code & Configuration Changes

*(Replaced local disk, SQL DB, and 24-hour cache code was commented out instead of deleted.)*

1. **Install NuGet packages** in `EcommerceAPI.csproj`:
   - `Azure.Storage.Blobs` (`12.30.2`) and `Azure.Identity` (`1.21.0`).
2. **Add config** in `appsettings.json` + `Common/Options/AzureStorageOptions.cs` (**no account keys**):
   ```json
   "AzureStorage": {
     "ServiceUri": "https://<STORAGE_ACCOUNT_NAME>.blob.core.windows.net",
     "ContainerName": "product-images"
   }
   ```
3. **Create `BlobStorageService` (`Services/Implementations/BlobStorageService.cs` + `IBlobStorageService.cs` + `DTOs/Products/ProductImageSasDto.cs`):**
   - Connects using `BlobServiceClient(new Uri(ServiceUri), new DefaultAzureCredential(credentialOptions))`.
   - **Upload:** Deletes previous `product-{id}.*` blobs, uploads validated stream as `product-{id}{extension}` with its `ContentType`.
   - **Download SAS:** Calls `GetUserDelegationKeyAsync(...)` (with a 5-minute clock-skew start buffer and **15-minute expiry**) and returns a read-only (`sp=r`, `sr=b`) **User Delegation SAS URL**.
4. **Refactor `ProductService.cs`, `IProductService.cs`, & `ProductController.cs`:**
   - Commented out SQL Server (`_productRepository`) lookups and `wwwroot/product-images` local disk logic; kept `ImageValidator` and size/extension checks.
   - Opened `POST /api/v1/products/{id}/image` to any authenticated `access_as_user` token.
   - Commented out `[ResponseCache(Duration = 86400)]` on `GET /api/v1/products/{id}/image` and returned `ProductImageSasDto` (`sasUrl`, `expiresAtUtc`).
5. **Register DI & Guard Error Logging (`Program.cs` & `Middlewares/ExceptionHandlingMiddleware.cs`):**
   - Validated `AzureStorageOptions` on startup (`ValidateOnStart()`) and registered `IBlobStorageService` as a **Singleton** (reuses token cache).
   - Wrapped `errorLogRepository.LogErrorAsync(...)` in `try/catch` so an unavailable SQL database (`TrainingDB`) does not mask Azure errors.

---

## Step 3: Troubleshooting & Fixes Applied

| Issue | Root Cause | Fix Applied |
|---|---|---|
| **Missing `TrainingDB` blocked image endpoints** | Old code stored random GUID filenames in SQL Server | Named blobs deterministically as `product-{id}{ext}` (zero DB dependency) + wrapped DB error logging in `try/catch` |
| **IAM `Add role assignment` greyed out** | `Contributor` manages resources, not RBAC/data access | Obtained IAM permission / assigned **`Storage Blob Data Contributor`** on the Storage Account |
| **`IMDSv2 probe failed` (`169.254.169.254`) timeout** | `DefaultAzureCredential` probed Azure VM metadata locally and aborted | Set `ExcludeManagedIdentityCredential = true` when `environment.IsDevelopment()` |
| **No Azure CLI / Visual Studio Azure workload on company laptop** | `winget` needed Windows Admin UAC and VS lacked `tokenprovider.json` | Set `ExcludeInteractiveBrowserCredential = false` in `Development` so `DefaultAzureCredential` opens a one-time browser login and caches the token in memory |
| **24-hour cache risk on SAS URLs** | `[ResponseCache(Duration = 86400)]` cached responses for 24h while SAS expires in 15m | Commented out `[ResponseCache]` on `DownloadImage` |

---

## Step 4: Verification Results

- **`POST /api/v1/products/1/image`** (Entra token + `form-data` `file`): **`200 OK`** (`product-1.jpg` created in `product-images` container, `Hot` tier).
- **`GET /api/v1/products/1/image`** (Entra token): **`200 OK`** returning User Delegation `sasUrl` (`skoid`, `sktid`, `sr=b`, `sp=r`, 15-minute `expiresAtUtc`).
- **SAS URL in browser & Postman (`No Auth`):** **`200 OK`** displays image; once expired after 15 minutes, Azure rejects it with `AuthenticationFailed` (`Signature not valid in the specified key time frame`).
- **Storage Browser (`product-images`):** Confirms uploaded blobs (`product-1.jpg`, `product-2.jpg`) in the **`Hot`** tier.

### Verification Screenshots

#### 1. Upload Image to Azure Blob Storage (`POST` → `200 OK`)
![Upload Product Image 200 OK](images/a2/postman-post-upload.png.png)

#### 2. Generate 15-Minute User Delegation SAS URL (`GET` → `200 OK`)
![Get 15-Minute SAS URL 200 OK](images/a2/postman-get-sas-url.png.png)

#### 3. Download Image in Browser via Valid SAS URL (`200 OK`)
![Valid SAS URL Displays Image](images/a2/browser-sas-valid.png.png)

#### 4. Expired SAS URL Blocked After 15 Minutes (`AuthenticationFailed`)
![Expired SAS URL Blocked](images/a2/browser-sas-expired.png.png)

#### 5. Uploaded Blobs Verified in Azure Storage Browser (`Hot` Tier)
![Blobs in Storage Browser](images/a2/storage-explorer-blobs.png.png)

