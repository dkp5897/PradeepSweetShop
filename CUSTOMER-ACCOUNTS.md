# Customer accounts and saved addresses

Visitors can browse without signing in. Customers can create an account and
sign in with either a verified mobile number or a verified email address.
Placing a Cash on Delivery order at checkout requires at least one verified
mobile number on the account (email-only accounts are prompted to verify a
mobile number inline at checkout). Additional mobile or email contacts can be
linked after verification from My account. Contacts belonging to another
customer are never merged automatically.

## SQL Server schema

| Table | Stored data and constraints |
| --- | --- |
| Customers | GUID ID, full name, Customer-only role, status, created/updated timestamps, rowversion |
| CustomerContacts | GUID ID, customer FK, Mobile/Email type, normalized unique contact, primary flag, verification timestamp; one primary per customer/type |
| CustomerAddresses | GUID ID, customer FK, label, recipient name/phone, address lines, landmark, city, district, state, six-digit pincode, default flag, timestamps, rowversion; maximum ten per customer and one default |
| VerificationChallenges | GUID ID, optional customer FK, purpose, normalized destination/type, HMAC code verifier, browser-token hash, expiry, attempt count, consumed timestamp, creation timestamp |
| CustomerSessions | GUID ID, customer FK, unique SHA-256 token hash, creation, last-seen, expiry and revocation timestamps |
| Orders (additions) | Nullable CustomerId, SourceAddressId and DeliveryPincode; existing delivery name/phone/email/address remain order-time snapshots |

Addresses and contacts are ordinary personal data in SQL Server, not application
encrypted fields. Restrict database access, protect backups and configure database
encryption for the deployment. Customers can access only their own profile,
addresses, receipts and paginated order history. Admin authentication is separate.

Deleting or editing a saved address preserves order snapshots. Existing orders
remain unlinked; matching a historical phone/email is not proof of ownership.
Rowversions reject stale profile/address edits. Address creation accepts a stable
client ID so retries do not create duplicate addresses.

## Verification and session behavior

Codes contain six random digits, expire after five minutes, allow five incorrect
attempts, are single-use, and require the browser that requested them. Only an
HMAC verifier is stored in SQL. Requests are throttled by IP and contact: a
60-second resend cooldown, five per hour and ten per day per contact.

Session tokens are random, stored only in HttpOnly/SameSite=Strict cookies;
SQL stores only their hashes. Production cookies require HTTPS. Sessions expire
after 30 days or seven idle days; at most five active sessions are retained.
Logout revokes the current session; logout everywhere revokes all sessions.
Contact changes require verification within five minutes and revoke other
sessions. Customer mutations and checkout validate ASP.NET antiforgery tokens.
Customer credentials and address details are not stored in localStorage.

## Local testing

Development explicitly uses `CustomerAuth:DeliveryMode=DevelopmentPickup`.
It writes each OTP to the ignored directory
`PradeepSweetShop.Api/.local/verification/<challengeId>.json` instead of sending
SMS/email. Codes are never returned by the API or written to application logs.
Consumed pickup files are removed; older files are removed on subsequent sends.
Do not use this mode for deployment.

The independent verification key is generated in the ignored
`PradeepSweetShop.Api/.local/customer-otp-key` file. Development antiforgery keys
are persisted in `.local/data-protection`. Keep these files private.

## Deployment

Back up the database. Apply `Data/upgrade-orders.sql` followed by
`Data/upgrade-customers.sql` from the Infrastructure directory before deploying the new API.
Development applies both automatically; production does not. The customer
upgrade is additive, transactional and repeatable. Provision a fresh production
database with the complete schema separately; these upgrade scripts expect the
original shop tables.

Set these through secret/configuration storage (environment names shown):

- `CustomerAuth__VerificationKey`: independently generated base64 secret of at least 64 random bytes, separate from JWT secret.
- `CustomerAuth__DeliveryMode=Providers`.
- `CustomerAuth__MobileProvider=WhatsApp`, `TwoFactor`, or `Sms` (default `Sms`).
- `CustomerAuth__AllowInsecureDevelopmentCookies=false`; serve the site over HTTPS.
- 2Factor.in (when `MobileProvider=TwoFactor`):
  - `CustomerAuth__TwoFactor__ApiKey`: 2Factor.in HTTP API key.
  - `CustomerAuth__TwoFactor__Channel`: `SMS` (default) or `VOICE`.
  - `CustomerAuth__TwoFactor__TemplateName`: optional approved OTP template name for SMS.
- WhatsApp Cloud API (when `MobileProvider=WhatsApp`):
  - `CustomerAuth__WhatsApp__PhoneNumberId`: Meta WhatsApp Business phone number ID.
  - `CustomerAuth__WhatsApp__AccessToken`: permanent System User access token from Meta Business Settings.
  - `CustomerAuth__WhatsApp__TemplateName`: approved Authentication template name (e.g., `login_verification_otp`).
  - `CustomerAuth__WhatsApp__LanguageCode`: template language code (default `en_US`).
  - `CustomerAuth__WhatsApp__ApiVersion`: Graph API version (default `v22.0`).
  - `CustomerAuth__WhatsApp__IncludeCopyCodeButton`: `true` (default) if the Authentication template includes a Copy Code button, or `false` if body-only.
- SMS (when `MobileProvider=Sms`): `CustomerAuth__Sms__Endpoint` and `CustomerAuth__Sms__ApiKey`.
  The endpoint must be HTTPS and accept POST JSON `{ destination, message }`
  with Bearer authentication. Adapt the sender to your selected provider's
  required API/template format before launch.
- Email: `CustomerAuth__Smtp__Host`, `Port` (default 587), `Username`,
  `Password`, and `From`. SMTP requires TLS.

Missing or failing providers fail verification delivery closed. Actual SMS/SMTP
delivery has not been validated without provider credentials. Persist ASP.NET
Data Protection keys securely and share them across replicas. Keep SQL, keys,
and provider credentials out of public logs and source control.

No account erasure workflow or automatic archival policy is implemented yet;
decide retention requirements before collecting real customer data.

## Validation

`tests/ApiChecks` runs real HTTP/SQL checks against a disposable database,
including role enforcement, CSRF, OTP replay, throttling, ownership, address
concurrency, snapshot preservation, mobile/email login and session revocation.
Run `dotnet run --project tests/ApiChecks/ApiChecks.csproj -- <repository-root>`.
Frontend checks: `npm run lint`, `npm test`, `npm run build` in the client folder.

Framework reference: [ASP.NET Core antiforgery](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0).
