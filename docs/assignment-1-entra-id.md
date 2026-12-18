# Assignment 1: Secure `EcommerceAPI` with Microsoft Entra ID

**Branch:** `azure-assignments`

---

## Step 1: Microsoft Entra ID Setup (Shared Registrations)
1. **API App Registration (`ProductInventoryAPI`):**
   - Exposed delegated scope: `access_as_user`
   - Application ID URI: `api://<API_CLIENT_ID>`
2. **Client App Registration (`AFDP - Postman Client`):**
   - Redirect URI: `http://localhost`
   - Delegated API permission: `access_as_user` (with Admin Consent)

> **Git Rule:** Never commit real Tenant IDs, Client IDs, Client Secrets, or Access Tokens in docs or Postman exports. Keep secrets local only.

---

## Step 2: Code & Config Changes

1. **Install package** in `EcommerceAPI.csproj`:
   - Added `Microsoft.Identity.Web` (`4.19.0`).
2. **Add Entra config** in `appsettings.json`:
   ```json
   "AzureAd": {
     "Instance": "https://login.microsoftonline.com/",
     "TenantId": "<TENANT_ID>",
     "ClientId": "<API_CLIENT_ID>"
   }
   ```
   - `Instance` + `TenantId` tell the API which Entra tenant to trust; `ClientId` identifies this API (`Audience` defaults to `<API_CLIENT_ID>` and `api://<API_CLIENT_ID>`).
3. **Update authentication & policies** in `Program.cs` (old code commented out):
   - Replaced `.AddJwtBearer(...)` with `.AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"))`.
   - Added `"Admin"` policy (`policy.RequireRole("Admin")`) so `[Authorize("Admin")]` checks the token's `roles` claim.
   - Mapped `"CanManageProducts"` and `"CanManageOrders"` to `policy.RequireRole("Admin")`.
4. **Protect `Controllers/Products/ProductController.cs`:**
   - Added `[Authorize]` and `[RequiredScope("access_as_user")]` at controller level.
   - Replaced `[Authorize(Policy = "CanManageProducts")]` on `Delete` with `[Authorize("Admin")]`.
5. **Add DB-free test endpoints** in `Controllers/DevAuthTestController.cs` *(Development-only, temporary while SQL DB is down)*:
   - `GET /api/dev/auth-test/scope`: verifies valid token + `access_as_user` scope (`200 OK`).
   - `DELETE /api/dev/auth-test/admin`: verifies `[Authorize("Admin")]` (`403` without `Admin` role, `200` with it).

---

## Step 3: Postman OAuth 2.0 Setup

Configure collection **Authorization → OAuth 2.0**:
- **Grant Type:** `Authorization Code` *(or `Authorization Code (With PKCE)`)*
- **Callback URL:** `http://localhost`
- **Auth URL:** `https://login.microsoftonline.com/<TENANT_ID>/oauth2/v2.0/authorize`
- **Access Token URL:** `https://login.microsoftonline.com/<TENANT_ID>/oauth2/v2.0/token`
- **Client ID:** `<POSTMAN_CLIENT_ID>`
- **Client Secret:** `<CLIENT_SECRET>` *(required because `http://localhost` is registered as `Web`)*
- **Scope:** `api://<API_CLIENT_ID>/access_as_user` *(add `offline_access` for refresh tokens)*
- **Client Authentication:** `Send client credentials in body`

---

## Step 4: Verification Results

| Test | Endpoint | Result | Why |
|---|---|---|---|
| No token | `GET /api/v1/products` | **`401 Unauthorized`** | Missing Bearer token |
| Expired token | `GET /api/dev/auth-test/scope` | **`401 Unauthorized`** | Token `exp` passed (stateless; API restarts don't invalidate active tokens) |
| Valid token + scope | `GET /api/dev/auth-test/scope` | **`200 OK`** | Signature, tenant, audience, and `scp: access_as_user` passed |
| Non-Admin on `DELETE` | `DELETE /api/dev/auth-test/admin` | **`403 Forbidden`** | Token has `access_as_user` but no `Admin` role in `roles` claim |

---

## Key Takeaways
- **`401` vs `403`:** `401` = invalid/missing/expired token; `403` = valid token missing required `scp` (`access_as_user`) or `roles` (`Admin`).
- **Legacy `/api/auth/login`:** Old local HMAC tokens are rejected (`401`) because `Program.cs` now validates only Entra ID `RS256` tokens.
- **Before submitting Postman collection:** Clear Client Secret and saved tokens in Postman before exporting.
