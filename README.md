# Used Medical Devices Marketplace — Backend API

Backend-only REST API (ASP.NET Core 10, SQL Server) for an academic marketplace
where users buy, sell, and donate **used medical devices**. There is no
frontend in this project: no Razor views, no `wwwroot`, no MVC pages. The API
is frontend-ready — a web/mobile client talks to it over JSON with JWT bearer
tokens, and Swagger UI documents every endpoint.

> **Upgraded to .NET 10 on 2026-11-23.** The project was originally built on
> .NET 8, but the target machine (Visual Studio 2026) has only .NET 10/11
> runtimes installed and no .NET 8 runtime, so it now targets `net10.0` with
> EF Core 10. No business logic, routes, or database schema changed in the
> upgrade.

## Scope

- **Two transaction types only: Sale and Donation.** No rental.
- **Online payment only** (simulated MockGateway), no cash on delivery.
- **No delivery-agent role** — deliveries are updated manually by an Admin.
- **No device recall and no post-delivery complaint window** (both are listed
  as Future Enhancements in the BRD, §33).
- Roles: **User** (buyer / seller / donor / beneficiary), **Admin** (multiple),
  **Reviewer** (merged Doctor + Technical Engineer; works on Cases with
  `case_type` Medical / Technical).
- Listing flow: Draft → Pending Check → Reviewer Technical Check → Admin
  Review → Approved / Rejected → Available, with a Verified Device Badge.
- Sale flow: Order → Payment (Pending → Initiated → Paid → Held/Reserved →
  Settled) → Reserved → Shipment → Delivery → Inspection → Accepted →
  Completed → Settlement. **Total = device price + shipping fee**
  (example: 5,000 + 200 = 5,200 EGP). Cancellation only before handover to
  the shipper.
- Donation flow: Donor lists → Reviewer Technical + Admin approve →
  Beneficiary request (identity + medical documents) → Reviewer Medical Case
  → Admin approval → Allocation → Fulfilled. **Both identity and medical
  verification must pass.**
- Device location is always derived from the **owner's profile**
  (governorate + city); it is never entered per listing. Governorate/city are
  also search filters.
- Commission is **0% initially** but configurable via
  `system_settings` key `PlatformCommissionPercent`.
- Reviews only after a completed order / fulfilled donation, one review per
  transaction per reviewer.
- Disputes are simplified: Open → Resolved, outcome as free text + action.

## Prerequisites

- Windows 10/11
- .NET 10 SDK
- SQL Server 2019+ / LocalDB / Express (the connection string in
  `appsettings.json` uses `(localdb)\MSSQLLocalDB` by default)

## Setup

1. Set the connection string in `appsettings.json`
   (`ConnectionStrings:DefaultConnection`) if you do not use LocalDB.
2. The database is created automatically from the EF Core migrations
   the first time you run the API — no manual step is needed.
3. Run the API:

   ```bash
   dotnet run
   ```

4. Base URLs: `https://localhost:5001` and `http://localhost:5000`
   (whichever port the launch profile reports — check the console output).
5. Swagger UI: `https://localhost:5001/swagger` (enabled in all
   environments for this academic demo).

On startup the API seeds lookup data (roles, governorates, cities, shipping
fees, system settings), demo accounts, and sample devices/transactions
(see `Data/SeedData.cs`). Seeding is idempotent and wrapped in try/catch, so
the API still starts if SQL Server is not reachable yet.

## Authentication

JWT bearer tokens (12 hours, `Jwt:ExpiryMinutes = 720` in `appsettings.json`).
There is no cookie auth and logout is stateless.

1. Register or log in: `POST /api/auth/register` / `POST /api/auth/login`.
2. Copy the `token` from the response.
3. In Swagger, click the **Authorize** button and paste the token.
   (Swagger adds the `Bearer` prefix for you.)
4. From any other client, send the header:

   ```
   Authorization: Bearer <token>
   ```

To log out, just discard the token on the client
(`POST /api/auth/logout` returns a success message saying exactly that).

Forgot-password is **simulated**: `POST /api/auth/forgot-password` returns
`{ resetToken: "DEMO-RESET", message }` — in production that token would be
e-mailed to the user. `POST /api/auth/reset-password` only accepts the token
`"DEMO-RESET"`.

### Demo accounts

All demo accounts use the password **`Demo@1234`**.

| Email | Role | Use for |
|---|---|---|
| `admin@demo.local` | Admin | Dashboard, listing/donation approvals, deliveries, disputes, settings |
| `reviewer@demo.local` | Reviewer | Technical + Medical cases |
| `seller@demo.local` | User | Owns the sample Sale listings |
| `buyer@demo.local` | User | Buys, pays, inspects |
| `donor@demo.local` | User | Owns the sample Donation listings |
| `beneficiary@demo.local` | User | Requests donated devices |

## Response contract

Every endpoint returns the same envelope:

```json
{ "success": true, "data": { "...": "..." }, "message": "...", "errors": null }
```

- Success: HTTP **200** (ok) or **201** (created).
- Failure: `success: false`, a `message`, and an `errors` list.
- Every list endpoint accepts `?page=1&pageSize=20` and returns
  `ApiResponse<PagedResult<T>>`:
  `{ "items": [...], "totalCount": 42, "page": 1, "pageSize": 20 }`.

### Status codes

| Code | Meaning |
|---|---|
| 200 | OK |
| 201 | Created |
| 400 | Validation failed (or a bad request body) |
| 401 | Unauthenticated (missing/invalid token, bad login, suspended account) |
| 403 | Forbidden (authenticated but wrong role / not a participant) |
| 404 | Not found |
| 409 | Conflict (device already reserved/sold, duplicate review, invalid state transition) |
| 500 | Unexpected server error |

## Endpoint map

All routes are under `/api`. `[Authorize]` means a JWT is required.

### Auth — `api/auth`
| Method | Route | Notes |
|---|---|---|
| POST | `/api/auth/register` | 201, returns `{ token, expiresAt, user }` |
| POST | `/api/auth/login` | Returns `{ token, expiresAt, user }` |
| POST | `/api/auth/logout` | `[Authorize]`; stateless |
| POST | `/api/auth/forgot-password` | Simulated; returns demo reset token |
| POST | `/api/auth/reset-password` | Token must be `DEMO-RESET` |
| GET | `/api/auth/me` | `[Authorize]` |

### Users — `api/users`
| Method | Route | Notes |
|---|---|---|
| GET | `/api/users/me` | Own profile |
| PUT | `/api/users/me` | Update own profile (name, phone, location) |
| POST | `/api/users/me/identity-verification` | Submit my identity proof `{ documentType, documentUrl }`; 201. 409 if a verification is already Pending or my identity is already Verified; a Rejected submission can be replaced |
| GET | `/api/users/me/identity-verification` | My latest identity verification (404 if none submitted yet) |
| GET | `/api/users/{id}` | Self or Admin |
| GET | `/api/users` | Admin, paged |

### Lookups — `api/governorates`, `api/cities` (anonymous)
| Method | Route |
|---|---|
| GET | `/api/governorates` |
| GET | `/api/governorates/{id}/cities` |
| GET | `/api/cities/{id}` |

### Shipping — `api/shipping-fees`
| Method | Route | Notes |
|---|---|---|
| GET | `/api/shipping-fees` | Paged |
| GET | `/api/shipping-fees/quote?fromGovernorateId&toGovernorateId` | Falls back to settings defaults (50 same / 150 other EGP) |
| POST / PUT / DELETE | `/api/shipping-fees[/{id}]` | Admin |

### Devices — `api/devices`
| Method | Route | Notes |
|---|---|---|
| GET | `/api/devices` | Anonymous; only Available. Filters: `q`, `brand`, `listingType`, `minPrice`, `maxPrice`, `condition`, `governorateId`, `cityId`, `sort` (`price_asc` \| `price_desc` \| `newest`), `page`, `pageSize` |
| GET | `/api/devices/{id}` | Non-Available listings visible only to owner/Admin |
| GET | `/api/devices/mine` | `[Authorize]` |
| POST | `/api/devices` | `[Authorize]`; 201; Draft. Price 0 only for Donation |
| PUT | `/api/devices/{id}` | `[Authorize]`; owner, Draft/Rejected only |
| POST | `/api/devices/{id}/submit-for-review` | `[Authorize]`; Draft/Rejected → PendingCheck, opens a Technical Case if none is open, notifies Reviewers |

### Orders — `api/orders`
| Method | Route | Notes |
|---|---|---|
| POST | `/api/orders` | `[Authorize]`; 201. Device must be Available + Sale. Total = price + shipping; commission from settings; Payment Pending |
| GET | `/api/orders/{id}` | Buyer / seller / Admin |
| GET | `/api/orders` | `[Authorize]`; my orders |
| POST | `/api/orders/{id}/pay` | `[Authorize]`; buyer; simulated MockGateway (card data never stored) |
| POST | `/api/orders/{id}/cancel` | `[Authorize]`; buyer; only Created/PaymentPending/Paid/Confirmed/Reserved and no delivery beyond Created; full refund if paid; device → Available; final status Cancelled |
| POST | `/api/orders/{id}/inspect` | `[Authorize]`; buyer; delivery must be DeliveryAttempt/Delivered. `decision`: `Accept` \| `Reject`. Accept → Completed + Settlement (price − commission) + Payment Settled + Device Sold. Reject → Delivery/Order Rejected |

### Donations — `api/donations`
| Method | Route | Notes |
|---|---|---|
| GET | `/api/donations/available` | Available Donation devices |
| POST | `/api/donations/{deviceId}/requests` | `[Authorize]`; 201. Creates the request (Pending) + NationalId/MedicalReport documents + Medical Case; also creates a Pending identity verification for the beneficiary from the NationalId document (reused if one is already Pending/Verified; a Verified identity is inherited by the new request); notifies Reviewers |
| GET | `/api/donations/requests` | `[Authorize]`; my requests |
| GET | `/api/donations/requests/{id}` | Beneficiary / donor / Admin |

### Reviewer — `api/reviewer` (`[Authorize(Roles="Reviewer")]`)
| Method | Route | Notes |
|---|---|---|
| GET | `/api/reviewer/cases?caseType&status` | Paged |
| GET | `/api/reviewer/cases/{id}` | |
| POST | `/api/reviewer/cases/{id}/verify` | Technical: Case Verified, device stays PendingCheck. Medical: request MedicalStatus Verified; if IdentityStatus also Verified → UnderReview |
| POST | `/api/reviewer/cases/{id}/reject` | `{ reason }`. Technical: Case Rejected, Device Rejected + reason. Medical: Case Rejected, request MedicalStatus Rejected + Status Rejected |
| POST | `/api/reviewer/cases/{id}/request-info` | `{ note }` → AdditionalInfoRequired + info-request note |
| POST | `/api/reviewer/cases/{id}/notes` | `{ note, isInfoRequest }` |

### Admin — `api/admin` (`[Authorize(Roles="Admin")]`)
| Method | Route | Notes |
|---|---|---|
| GET | `/api/admin/dashboard` | Counts + recent orders/audit |
| GET | `/api/admin/users` | Paged |
| POST | `/api/admin/users/{id}/suspend`, `.../unsuspend` | |
| GET | `/api/admin/identity-verifications` | Paged |
| POST | `/api/admin/identity-verifications/{id}/verify` | `{ approve, notes }`; syncs pending donation requests' IdentityStatus |
| GET | `/api/admin/listings` | PendingCheck / Rejected / Available |
| POST | `/api/admin/listings/{id}/approve` | Requires PendingCheck + latest Technical Case Verified → Available + badge |
| POST | `/api/admin/listings/{id}/reject` | `{ reason }` |
| GET | `/api/admin/orders` | Paged |
| GET | `/api/admin/deliveries` | Optional `?status=` |
| POST | `/api/admin/deliveries/{id}/update` | `{ status, trackingNumber, shippingProvider, note }`; manual; sets UpdatedByAdminId; notifies buyer on DeliveryAttempt |
| GET | `/api/admin/donations` | Paged |
| POST | `/api/admin/donations/{id}/approve` | Requires identity + medical Verified |
| POST | `/api/admin/donations/{id}/reject` | `{ reason }` |
| POST | `/api/admin/donations/{id}/fulfill` | Device Donated + Delivery created |
| GET | `/api/admin/payments`, `/api/admin/refunds` | Paged |
| GET | `/api/admin/disputes` | Paged |
| POST | `/api/admin/disputes/{id}/resolve` | `{ note, action, refundAmount }`; optional MockGateway refund (Paid / Held / Settled payments; refunding a Settled payment reverses the seller's settlement); 409 if a refund was requested but no refundable payment exists; order → Resolved |
| GET | `/api/admin/reports` | Filters: `governorateId`, `cityId`, `listingType`, `deviceStatus`, `orderStatus`, `paymentStatus`, `from`, `to` |
| GET | `/api/admin/audit-log` | Latest 200 entries |
| GET | `/api/admin/settings` | |
| PUT | `/api/admin/settings/{key}` | `{ value }` (e.g. `PlatformCommissionPercent`) |

### Deliveries — `api/deliveries`
| Method | Route | Notes |
|---|---|---|
| GET | `/api/deliveries` | Admin; optional `?status=` |
| GET | `/api/deliveries/{id}` | Buyer / seller / beneficiary / Admin |
| GET | `/api/deliveries/order/{orderId}` | |
| GET | `/api/deliveries/donation/{donationRequestId}` | |

### Disputes — `api/disputes`
| Method | Route | Notes |
|---|---|---|
| POST | `/api/disputes` | `[Authorize]`; 201. Order → Disputed; notifies Admin |
| GET | `/api/disputes/mine` | `[Authorize]` |
| GET | `/api/disputes/{id}` | Opener / seller / Admin |
| POST | `/api/disputes/{id}/evidence` | `{ fileUrl, note }` |

### Messages — `api/conversations`
| Method | Route | Notes |
|---|---|---|
| GET | `/api/conversations` | `[Authorize]`; my conversations |
| GET | `/api/conversations/{id}` | Marks the other participant's messages read |
| POST | `/api/conversations/{id}/messages` | `[Authorize]`; 201 |
| POST | `/api/conversations/start` | `{ otherUserId, deviceId?, orderId?, donationRequestId? }`; returns the existing conversation if one matches |

### Notifications — `api/notifications`
| Method | Route | Notes |
|---|---|---|
| GET | `/api/notifications` | `[Authorize]`; mine, newest first |
| POST | `/api/notifications/{id}/read` | |
| POST | `/api/notifications/read-all` | |

### Reviews — `api/reviews`
| Method | Route | Notes |
|---|---|---|
| POST | `/api/reviews` | `[Authorize]`; 201. Only after Completed order / Fulfilled donation; participant only; one review per transaction per reviewer (409 otherwise) |
| GET | `/api/reviews/user/{userId}` | Reviews received by a user |
| GET | `/api/reviews/mine` | Reviews I received |

### Settings — `api/settings`
| Method | Route | Notes |
|---|---|---|
| GET | `/api/settings` | Public: `PlatformCommissionPercent`, `SiteName`, shipping defaults. Full management stays in Admin (`/api/admin/settings`) |

## curl examples

```bash
BASE=https://localhost:5001

# Register
curl -k -X POST $BASE/api/auth/register -H "Content-Type: application/json" -d '{
  "fullName": "Test User", "email": "test@example.com", "password": "Test@1234",
  "phoneNumber": "01000000099", "governorateId": 1, "cityId": 1 }'

# Login (demo buyer)
TOKEN=$(curl -ks -X POST $BASE/api/auth/login -H "Content-Type: application/json" \
  -d '{"email":"buyer@demo.local","password":"Demo@1234"}' | python3 -c "import sys,json;print(json.load(sys.stdin)['data']['token'])")

# List available devices
curl -k $BASE/api/devices?page=1\&pageSize=20

# Create an order (device 1 = sample wheelchair, 5000 EGP, Cairo -> Giza)
curl -k -X POST $BASE/api/orders -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" -d '{
  "deviceId": 1, "deliveryAddress": "12 Dokki St, Giza",
  "deliveryGovernorateId": 2, "deliveryCityId": 4 }'

# Pay for order 1 (simulated — card data is never stored)
curl -k -X POST $BASE/api/orders/1/pay -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" -d '{
  "cardHolder": "Mona Buyer", "cardNumber": "4111111111111111",
  "expiry": "12/28", "cvv": "123" }'
```

## CORS

The frontend origins allowed are configured in `appsettings.json`:

```json
"Cors": { "AllowedOrigins": ["http://localhost:3000", "http://localhost:5173", "http://localhost:4200"] }
```

Edit that array and restart the API to change them. The `Frontend` policy
allows any header/method and credentials for those origins.

## What is simulated

- **Payments**: `MockGateway` — no real gateway, no card data is ever stored
  (only the card holder name labels the mock transaction).
- **Email / SMS notifications**: recorded as in-app `Notification` rows only;
  nothing is actually sent.
- **File uploads**: there is no upload endpoint; photos and documents are URL
  fields (`PhotoUrl`, `IdentityDocumentUrl`, `MedicalDocumentUrl`, evidence
  `fileUrl`).
- **Forgot/reset password**: the demo token `DEMO-RESET` stands in for an
  e-mailed reset link.

## Project structure

```
UsedMedicalDevicesMarketplace.csproj   # net10.0, JwtBearer + Swashbuckle, XML docs
Program.cs                             # API-only pipeline: exception middleware,
                                       # Swagger (always on), JWT, CORS, MapControllers
appsettings.json                       # Connection string, Jwt, Cors
Controllers/                           # API controllers only (no Views)
  AuthController.cs  UsersController.cs  LookupController.cs
  ShippingFeesController.cs  DevicesController.cs  OrdersController.cs
  DonationsController.cs  ReviewerController.cs  AdminController.cs
  DeliveriesController.cs  DisputesController.cs  MessagesController.cs
  NotificationsController.cs  ReviewsController.cs  SettingsController.cs
DTOs/                                # Request/response DTOs (no EF entities leak)
  ApiResponse.cs  AuthDtos.cs  DeviceDtos.cs  OrderDtos.cs  DonationDtos.cs
  CaseDtos.cs  DisputeDtos.cs  ReviewDtos.cs  MessageDtos.cs  SharedDtos.cs
  Mapping.cs                         # Manual entity -> DTO mapping
Middleware/ExceptionMiddleware.cs    # Global handler -> ApiResponse envelope
Models/                              # EF Core entities + Statuses constants
Data/AppDbContext.cs  Data/SeedData.cs
Services/                            # JwtTokenService, PasswordHasher (PBKDF2),
  NotificationService.cs  AuditService.cs  ShippingService.cs
  MockPaymentService.cs  UserExtensions.cs
```

## Troubleshooting

- **SQL Server not reachable / LocalDB missing**: check
  `ConnectionStrings:DefaultConnection` in `appsettings.json`. The API still
  starts (seeding is skipped with a warning) but endpoints will fail until the
  database is up. Install SQL Server Express/LocalDB or point the string at an
  existing instance.
- **Database is empty / tables missing**: check that SQL Server/LocalDB is
  up and restart — the API applies the EF Core migrations on startup, then
  seeding fills roles, governorates, cities, fees, settings, and demo data.
- **401 on every call**: the JWT may be expired (12h) or missing. Log in again
  and send `Authorization: Bearer <token>`. In Swagger use the Authorize button.
- **403 on an admin/reviewer endpoint**: the signed-in account does not have
  that role — log in with the matching demo account (see the table above).
- **409 when creating an order / paying**: the device is no longer Available
  (already reserved/sold, or another open order exists for it).
- **409 when approving a listing**: the listing must be PendingCheck and its
  latest Technical case must be Verified (reviewer first).
- **409 when approving a donation**: both identity and medical verification
  must be Verified first.
- **JWT key error at startup**: `Jwt:Key` must be at least 32 characters.
  Change it in `appsettings.json` (and never use the dev default in production).
