# Backend architecture

The shop is a modular monolith with inward dependencies:

```
API controllers -> Application services -> repository/security ports
                          |                          ^
                          v                          |
                        Domain                 Infrastructure
```

API startup is the composition root: it registers application services and
infrastructure adapters and performs development database initialization.

## Responsibilities

| Project | Responsibility |
| --- | --- |
| Domain | Entities, contact normalization, order transition/payment policies and delivery-fee rules; no project/package dependencies |
| Application | Use cases, request/response contracts, service interfaces, persistence/security/notification ports; references Domain only |
| Infrastructure | EF context/configuration, SQL scripts, repositories, transactions/locks, cryptography/JWT issuing, SMTP/SMS/pickup adapters |
| API | Routing, authorization/rate limits, model validation, antiforgery, claims/cookies, mapping application outcomes to HTTP, SignalR, dependency registration |

Every controller delegates to an application service. Controllers have no
DbContext, repository, SQL or EF dependency. The SignalR hub delegates admin
session validation and does not query the database.

## Services and interfaces

- `ICustomerVerificationService` / `CustomerVerificationService`: OTP request,
  verification, registration and contact-linking workflow.
- `ICustomerProfileService` / `CustomerProfileService`: profile and contact management.
- `ICustomerAddressService` / `CustomerAddressService`: owned addresses, defaults,
  limits, optimistic concurrency and retry-safe creation.
- `ICustomerSessionService` / `CustomerSessionService`: session revocation.
- `ICustomerSessionValidator` / `CustomerSessionValidator`: session authentication.
- `IOrderService` / `OrderService`: checkout, receipts, history and fulfillment.
- `ICategoryService`, `IProductService`: catalog operations.
- `IReviewService`: reviews and moderation.
- `IAdminAuthService`: admin login, password changes and session validation.

Persistence ports are operation-focused: `IVerificationStore`,
`ICustomerProfileStore`, `ICustomerAddressStore`, `ICustomerSessionStore`,
`IOrderStore`, `IOrderQueries`, `ICatalogStore`, `IReviewStore`, `IAdminStore`.
They expose domain objects or materialized read results, never DbSet/IQueryable.
Their EF implementations in Infrastructure contain queries and atomic mutations.

`IUnitOfWork` owns save/transaction/lock operations. Application services choose
transaction boundaries; repositories share the scoped DbContext and never commit
independently. Early returns dispose and roll back uncommitted transactions.
Checkout locking, conditional stock reservation, single-use OTP locking,
rowversions and cancellation restocking retain their SQL concurrency guarantees.

## SOLID and patterns

- **Single responsibility:** HTTP adapters, customer workflows, ordering,
  persistence, cryptography and provider adapters have separate responsibilities.
- **Open/closed:** another verification provider is an adapter registered at
  composition, without modifying the account workflow.
- **Substitution:** services work with test doubles and EF implementations through
  the same ports. SQL integration checks cover behavior doubles cannot model.
- **Interface segregation:** verification, profiles, addresses and sessions use
  separate service/persistence contracts. Artifact cleanup is separate from
  delivery because external providers cannot retract messages.
- **Dependency inversion:** Application owns the ports. Infrastructure and API
  implement them; Application and Domain reference neither outer project.

The patterns used are application services, focused repositories/query ports,
Unit of Work, domain policies, and verification Strategy/Adapter implementations.
There is no generic CRUD repository or mediator added just to increase layers.

`AppResult`/`Outcome` describes application outcomes; API's `ApiResults` maps them
to status codes, locations and pagination headers. Services never construct
IActionResult or access HttpContext. Cookie transport is an application port
implemented by API. SignalR implements the notification port and handles delivery
failures after successful commits.

## Checks

From the repository root:

```
dotnet build PradeepSweetShop.slnx
dotnet run --project tests/ArchitectureChecks -- .
dotnet run --project tests/ServiceChecks -- .
dotnet run --project tests/ApiChecks -- .
```

- Architecture checks enforce project reference direction, no EF/HTTP in the
  inner layers and no database/repository access in any controller. Provider
  checks cover routing, environment restrictions, cleanup and gateway failures.
- ServiceChecks references Application only. Ownership, stale edits, address
  limits, transaction disposal, order policies, cancellation and post-commit
  notification ordering run without a database, EF or HTTP server.
- ApiChecks uses real SQL/HTTP in a disposable database for authentication, CSRF,
  OTPs, ownership, catalog operations, retries, concurrency, inventory, reviews,
  snapshots, SignalR and admin password rotation.

Database schema and configuration names are preserved. Upgrade scripts now live
in `PradeepSweetShop.Infrastructure/Data`, embedded in that assembly.

## Limits and future work

- Frontend feature modules/hooks are a separate refactor.
- Notifications remain best-effort after commit. Add a transactional outbox if
  durable delivery becomes a product requirement.
- Real SMTP delivery requires credentials and a provider smoke test. Email-first
  registration is not part of this structural change.
- Some application response bodies retain anonymous-object shapes inside
  AppResult for API compatibility; typed response contracts can be expanded.
