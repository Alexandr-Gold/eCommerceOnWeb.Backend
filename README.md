eCommerceOnWeb.Backend

A backend application for an electronics e-commerce store, built with 
.NET 8, ASP.NET Core Web API, Entity Framework Core, and PostgreSQL.

The project follows Clean Architecture and Domain-Driven Design (DDD) 
principles, with CQRS-style application handling using MediatR.

The primary goal is to build a maintainable, production-oriented backend
with clear separation of concerns, explicit domain rules, and reliable 
data persistence.

1. Technology Stack

Category

Technologies

Platform

.NET 8, ASP.NET Core Web API

Architecture

Clean Architecture, Domain-Driven Design, CQRS

Application

MediatR, FluentValidation, Result Pattern

ORM

Entity Framework Core 8

Database

PostgreSQL 16

Query Layer

Ardalis.Specification

Infrastructure

Docker Compose, Redis, Garage

Error Handling

IExceptionHandler, ProblemDetails

Testing

xUnit, FluentAssertions

Database Testing

PostgreSQL Integration Tests, Respawn

2. Architecture

The solution follows Clean Architecture principles.

The main projects are organized as follows:

eCommerceOnWeb.Backend
│
├── Domain
│   └── Business entities, aggregates, value objects,
│       domain events and business rules
│
├── Application
│   └── Commands, queries, handlers, validators,
│       application interfaces and error handling
│
├── Persistence
│   └── EF Core, PostgreSQL, DbContext,
│       entity configurations, repositories and migrations
│
└── WebApi
    └── API endpoints, dependency injection,
        global exception handling and Swagger

Project Dependencies

Domain — independent of the other application layers.

Application — depends on Domain.

Persistence — depends on Application and Domain.

WebApi — composes Application and Persistence.

Architectural Principles

Domain-Driven Design with explicit aggregate boundaries.

Clean Architecture with dependency inversion.

CQRS-style separation of commands and queries.

MediatR for application request handling.

Result Pattern for expected application errors.

FluentValidation for request validation.

Repository abstractions and specifications for data access.

Domain Events for communicating domain changes.

Transactional Outbox for reliable domain event publishing.

3. Implemented Functionality

The current development focus is the Product aggregate.

Product Domain

The Product aggregate includes:

Product identity: Name, SKU, GTIN and Model Number.

Price represented by the Money value object.

Shipping dimensions represented by the Dimensions value object.

Warranty and stock management.

Product lifecycle and status transitions.

Product image management.

Dynamic product attributes stored as PostgreSQL JSONB.

Soft deletion.

Domain Events.

Transactional Outbox for reliable domain event publishing.

Product Status Lifecycle

The current Product lifecycle supports:

Draft

Active

Inactive

Discontinued

Business rules control allowed state transitions and modifications 
depending on the product status.

Product Lifecycle Commands (Admin API)

Admin-only commands, idempotent, result-driven:

- Activate    — Draft/Inactive -> Active. Guards: Description (non-empty),
                Price > 0, main image (IsMain = true). Discontinued -> 422
                (Products.Terminal); Deleted -> 422 (Products.Deleted);
                Active -> no-op.
- Deactivate  — Active -> Inactive. Draft -> 422 (Products.InvalidStatusTransition);
                Discontinued -> 422 (Products.Terminal); Inactive -> no-op.
- Discontinue — Any non-terminal -> Discontinued. Terminal — re-activation
                forbidden. Optional Reason (stored in ProductDiscontinuedEvent).
- Delete      — Soft delete (IsDeleted = true). Requires StockQuantity == 0 or
                Terminal. Idempotent. Sets ProductDeletedEvent.

Database Integrity

PostgreSQL enforces data integrity through:

Unique SKU index.

Partial unique GTIN index (WHERE gtin IS NOT NULL).

Foreign keys for Category and Brand.

GIN index for JSONB product attributes.

Additional indexes for frequently queried relationships.

Unique slug index on categories.

Unique name and slug indexes on brands.

Partial index on outbox_messages (WHERE processed_on_utc IS NULL) for the OutboxProcessor.

Index on outbox_messages (processed_on_utc) for retention cleanup.

Application Features

Implemented application functionality includes:

Product creation.

Product retrieval.

Product details query (public catalog — Active only).

Catalog products query with filters: CategoryId, BrandId, SearchTerm (ILIKE by Name / Sku), JSONB attributes (attributes @> {"Values": {...}}::jsonb, GIN index), pagination.

Admin product details (IgnoreQueryFilters — Draft/Active/Inactive/Discontinued
and soft-deleted; includes MainImageUrl, Attributes, Dim*, ModelNumber).

Product lifecycle commands (activate, deactivate, discontinue, delete).

Category creation (Admin API).

Brand creation (Admin API).

Product image upload (multipart, S3).

Admin products query with status filter and soft-deleted visibility.

Request validation.

Application-level error handling.

Database constraint violation abstraction.

Admin API

Categories:
  POST /api/admin/categories        — CreateCategoryCommand (Name, Slug, Description?).
                                      201 Created + { id }; 409 Categories.SlugAlreadyExists.

Brands:
  POST /api/admin/brands            — CreateBrandCommand (Name, Slug, Description?).
                                      201 Created + { id };
                                      409 Brands.SlugAlreadyExists / Brands.NameAlreadyExists.

Products (Admin):
  POST   /api/admin/products                   — CreateProductCommand -> Draft.
                                                 201 Created + Location + { id }.
  GET    /api/admin/products/{id}              — AdminProductEditDto (IgnoreQueryFilters:
                                                 Draft/Active/Inactive/Discontinued/soft-deleted;
                                                 includes MainImageUrl, Attributes, Dim*, ModelNumber).
  PUT    /api/admin/products/{id}              — UpdateProductCommand -> 204.
  POST   /api/admin/products/{id}/images       — UploadProductImageCommand (multipart, S3) -> 201.
  POST   /api/admin/products/{id}/activate     — ActivateProductCommand -> 204.
  POST   /api/admin/products/{id}/deactivate   — DeactivateProductCommand -> 204.
  POST   /api/admin/products/{id}/discontinue  — DiscontinueProductCommand (optional Reason) -> 204.
  DELETE /api/admin/products/{id}              — DeleteProductCommand (soft) -> 204.
  GET    /api/admin/products                   — GetProductsForAdminQuery (filter by CategoryId /
                                                 BrandId / Status / SearchTerm; soft-deleted visible).

Catalog (public):
  GET /api/catalog/products                    — GetProductsWithPaginationQuery — Active only.
    Filters:
      ?categoryId=<guid>
      ?brandId=<guid>
      ?searchTerm=<string>                     — Name / Sku, ILIKE
      ?attributes[Color]=Desert+Titanium&attributes[Storage]=256GB
                                                — JSONB contains (@>); exact match,
                                                  case-sensitive, values as strings;
                                                  GIN index IX_products_attributes_gin
      ?pageIndex=<int>&pageSize=<int>           — default 1 / 10; max 100
    Example:
      curl -g "https://localhost:7057/api/catalog/products?attributes[Color]=Desert+Titanium"
    NOTE: Swagger UI renders Dictionary as additionalProp* (no attributes[]
    prefix) — use curl with ?attributes[Key]=Value for the attributes filter.
  GET /api/catalog/products/{id}               — GetProductDetailsQuery — Active only;
                                                 Draft/Inactive/Discontinued/soft-deleted -> 404.

HTTP status codes (ApiControllerBase.MapErrorToStatusCode):

  404 — Products.NotFound / NotAvailable, Categories.NotFound, Brands.NotFound.
  409 — Products.SkuAlreadyExists / GtinAlreadyExists / ImageAlreadyExists,
        Categories.SlugAlreadyExists,
        Brands.SlugAlreadyExists / NameAlreadyExists.
  422 — Products.Terminal / Deleted / InvalidStatusTransition / MissingDescription /
        MissingPrice / MissingMainImage / CannotDeleteWithStock /
        InvalidCreateProductRequest / InvalidUpdateProductRequest / InvalidAddImageRequest,
        Categories.InvalidCreateCategoryRequest,
        Brands.InvalidCreateBrandRequest.
  500 — Products.PersistenceError, Categories.PersistenceError, Brands.PersistenceError.
  502 — Products.StorageUploadFailed.

Seed Data (Dev vs Prod)

Development (ASPNETCORE_ENVIRONMENT=Development — default `dotnet run`):

On startup, Program.cs applies migrations (context.Database.MigrateAsync()) and
runs demo seed (ECommerceDbContextSeed.SeedDemoDataAsync):

  CategorySeeder       -> Smartphones
  BrandSeeder          -> Apple
  ProductSeeder        -> Apple iPhone 16 Pro 256GB (Draft)
  ProductImageSeeder   -> 2 images (main + gallery)

Result: catalog is populated on first run — no manual setup required.

All seeders are idempotent (AnyAsync / SingleOrDefaultAsync) — restarting the
application does not duplicate or overwrite data edited via Admin API.

Production (ASPNETCORE_ENVIRONMENT=Production):

  NO demo seed. Categories, brands, products, images are created via Admin API
  (POST /api/admin/categories, POST /api/admin/brands, POST /api/admin/products,
   POST /api/admin/products/{id}/images, POST /api/admin/products/{id}/activate)
  or imported from external systems (1C / ERP).

  Migrations are applied via pipeline (dotnet ef database update) — not on startup.

  Product.Create requires non-empty CategoryId / BrandId — create at least one
  category and brand via Admin API before creating products.

Reliable Domain Events (Transactional Outbox)

Domain events are persisted to outbox_messages in the same transaction as the business change. A background OutboxProcessor reads unprocessed rows (FOR UPDATE SKIP LOCKED, explicit transaction) and publishes them via MediatR (IPublisher.Publish).

At-least-once delivery; idempotency key = OutboxMessage.Id = DomainEvent.EventId.

Retry with retry_count, error; dead-letter after MaxRetries (5) — manual review via processed_on_utc IS NULL AND retry_count >= 5.

Batch size 20, polling interval 5s.

Retention cleanup: processed messages older than 7 days are deleted by OutboxCleanupService (hourly). Dead-letter messages (retry_count >= 5) are not auto-deleted — manual review via SELECT * FROM outbox_messages WHERE processed_on_utc IS NULL AND retry_count >= 5.

Metrics (OpenTelemetry / Prometheus at /metrics):
- outbox.messages.handled{result="processed|failed|dead_lettered"} — total handled.
- outbox.messages.pending — current unprocessed count (ObservableGauge, DB count on scrape).
- outbox.messages.cleaned_up — total deleted by retention.

4. Solution Structure

eCommerceOnWeb.Backend/
│
├── README.md
├── docker-compose.yml
├── garage.toml
├── .env.example
├── .editorconfig
├── .gitignore
├── eCommerceOnWeb.Backend.sln
│
├── eCommerceOnWeb.Backend.Domain/
│   └── Aggregates/
│       ├── BrandAggregate/       (Brand, BrandConstraints, Events)
│       ├── CategoryAggregate/    (Category, CategoryConstraints)
│       └── ProductAggregate/     (Product, ProductImage, Money, Dimensions,
│                                  ProductAttributes, Events, ProductErrorCodes)
│
├── eCommerceOnWeb.Backend.Application/
│   ├── Common/
│   │   ├── Interfaces/           (IECommerceDbContext, IStorageService, ...)
│   │   └── Outbox/               (OutboxMessage, OutboxMetrics)
│   └── Features/
│       ├── Brands/
│       │   ├── Admin/Commands/CreateBrand/
│       │   └── Errors/           (BrandErrors)
│       ├── Categories/
│       │   ├── Admin/Commands/CreateCategory/
│       │   └── Errors/           (CategoryErrors)
│       └── Products/
│           ├── Admin/Commands/   (CreateProduct, UpdateProduct, UploadProductImage,
│           │                      AddProductImage, ActivateProduct, DeactivateProduct,
│           │                      DiscontinueProduct, DeleteProduct)
│           ├── Admin/Queries/    (GetProductsForAdmin, GetProductForEdit)
│           ├── Catalog/Queries/  (GetProducts, GetProductDetails)
│           │                      — ProductQueryableExtensions.WhereAttributesContain
│           ├── DTOs/             (ProductAttributeDto, AdminProductEditDto, ...)
│           ├── Errors/           (ProductErrors)
│           ├── EventHandlers/    (ProductCreatedEventHandler)
│           └── Helpers/          (AttributeValueConverter, ProductDbUpdateExceptionMapper)
│
├── eCommerceOnWeb.Backend.Persistence/
│   ├── Contexts/
│   │   ├── ECommerceDbContext.cs
│   │   ├── ECommerceDbContextSeed.cs   (SeedDemoDataAsync — dev only)
│   │   └── EntityTypeConfigurations/
│   ├── Migrations/
│   ├── Outbox/                   (OutboxProcessor, OutboxCleanupService)
│   ├── Repositories/
│   └── Services/                 (Seed/, GarageStorageService)
│
├── eCommerceOnWeb.Backend.WebApi/
│   ├── Contracts/Admin/          (UpdateProductRequest, DiscontinueProductRequest, ...)
│   ├── Controllers/
│   │   ├── Admin/                (AdminProductsController, AdminCategoriesController,
│   │   │                          AdminBrandsController)
│   │   └── Catalog/              (ProductsController — read-only, Active only)
│   ├── Endpoints/                (debug endpoints — Development only)
│   └── Common/                   (GlobalExceptionHandler, ...)
│
├── eCommerceOnWeb.Backend.Domain.UnitTests/
├── eCommerceOnWeb.Backend.Application.UnitTests/
└── eCommerceOnWeb.Backend.Persistence.IntegrationTests/

5. Prerequisites

The following tools are required for local development:

.NET 8 SDK

Docker Desktop

Git

Visual Studio 2022 (recommended)

6. Local Development Setup

Step 1. Clone the repository

git clone <YOUR_GITHUB_REPOSITORY_URL>
cd eCommerceOnWeb.Backend

Step 2. Start infrastructure services

The project uses Docker Compose to run its local infrastructure.

From the repository root:

docker compose up -d

Check the running containers:

docker compose ps

Configured services:

Service

Container

Port

PostgreSQL 16

ecommerce_postgres

5432

pgAdmin

ecommerce_pgadmin

5050

Redis 7

ecommerce_redis

6379

Garage

ecommerce_garage

3900, 3902

Garage runs in single-node mode; the default bucket and credentials are provisioned on startup via GARAGE_DEFAULT_* environment variables (S3_ACCESS_KEY, S3_SECRET_KEY, S3_BUCKET_NAME from .env — see .env.example).

Port 3900 is the S3 API endpoint; port 3902 is the Garage Web UI / public URL prefix.

The Garage service reads S3_ACCESS_KEY, S3_SECRET_KEY, S3_BUCKET_NAME, S3_API_PORT (default 3900), and S3_WEB_PORT (default 3902) from .env (see .env.example).

Step 3. Configure the database connection

The WebApi project uses the DefaultConnection connection string.

For local development, use .NET User Secrets rather than storing 
passwords in application settings.

Initialize User Secrets (only if the project has not already been initialized):

dotnet user-secrets init --project "eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"

Set the local connection string:

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=ecommerce_db;Username=db_admin;Password=YOUR_LOCAL_POSTGRES_PASSWORD" --project "eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"

Use the PostgreSQL credentials configured in your local Docker 
environment.

Step 3.1. Configure Storage (Garage S3) settings

The WebApi validates StorageSettings on startup (ValidateOnStart): ServiceUrl, BucketName, AccessKey, SecretKey, and PublicBaseUrl are required. Without them WebApi will not start.

Use the same values as in .env / docker-compose (S3_ACCESS_KEY, S3_SECRET_KEY, S3_BUCKET_NAME):

dotnet user-secrets set "StorageSettings:ServiceUrl" "http://localhost:3900" --project "eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"

dotnet user-secrets set "StorageSettings:BucketName" "ecommerce-bucket" --project "eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"

dotnet user-secrets set "StorageSettings:AccessKey" "YOUR_S3_ACCESS_KEY" --project "eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"

dotnet user-secrets set "StorageSettings:SecretKey" "YOUR_S3_SECRET_KEY" --project "eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"

dotnet user-secrets set "StorageSettings:PublicBaseUrl" "http://ecommerce-bucket.web.garage.localhost:3902" --project "eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"

ServiceUrl is the Garage S3 API endpoint (port 3900). PublicBaseUrl is the public URL prefix used to build image URLs returned by the API (port 3902, pattern http://<bucket>.<web-host>:3902).

StorageSettings:Region is optional — default "garage" is required by Garage S3 API and is set automatically.

Step 4. Apply database migrations (optional in Development)

The project uses Entity Framework Core migrations.

In Visual Studio 2022, open Package Manager Console and execute:

Update-Database -Context ECommerceDbContext -Project eCommerceOnWeb.Backend.Persistence -StartupProject eCommerceOnWeb.Backend.WebApi

The migration command explicitly specifies ECommerceDbContext.

Note: in Development, migrations are applied automatically on startup
(Program.cs — context.Database.MigrateAsync()). Manual migration is needed
for Production (pipeline) or when running the app with
ASPNETCORE_ENVIRONMENT=Production.

Step 5. Build the solution

dotnet build

Step 6. Run the Web API

dotnet run --project eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj

Swagger UI is available at /swagger when enabled for the current 
application environment.

Use the application URL printed in the console or configured in the 
WebApi launch settings.

In Development (default), on startup Program.cs applies migrations and runs
demo seed (ECommerceDbContextSeed.SeedDemoDataAsync) — Smartphones / Apple /
iPhone 16 Pro / 2 images. Catalog is populated on first run.

7. Database Configuration

The project uses separate databases for development and integration 
testing.

Database

Purpose

ecommerce_db

Main development database

ecommerce_test_db

Integration testing database

Both databases can run on the same PostgreSQL server, but integration 
tests must never modify the development database.

Integration Test Connection

The integration test project uses the following User Secrets key:

ConnectionStrings:DefaultConnection

Initialize and configure it for the integration test project:

dotnet user-secrets init --project "eCommerceOnWeb.Backend.Persistence.IntegrationTests/eCommerceOnWeb.Backend.Persistence.IntegrationTests.csproj"

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=ecommerce_test_db;Username=db_admin;Password=YOUR_LOCAL_POSTGRES_PASSWORD" --project "eCommerceOnWeb.Backend.Persistence.IntegrationTests/eCommerceOnWeb.Backend.Persistence.IntegrationTests.csproj"

Use the same PostgreSQL credentials configured for your local Docker 
environment.

The integration test infrastructure validates the database name before 
applying migrations or running database operations.

8. Testing

The solution contains three test projects.

Domain.UnitTests

Tests domain entities, aggregates, value objects, business invariants, 
and domain events.

Run:

dotnet test eCommerceOnWeb.Backend.Domain.UnitTests/eCommerceOnWeb.Backend.Domain.UnitTests.csproj

Application.UnitTests

Tests application-layer behavior and request handling.

Run:

dotnet test eCommerceOnWeb.Backend.Application.UnitTests/eCommerceOnWeb.Backend.Application.UnitTests.csproj

Persistence.IntegrationTests

Tests EF Core persistence behavior against a dedicated PostgreSQL 
database.

Coverage includes:

Product creation and persistence.

Unique SKU and GTIN constraints.

Category and Brand foreign key constraints.

Soft deletion and query filters.

JSONB product attributes.

Database constraint violation handling.

Outbox: OutboxMessage round-trip, SaveChangesAsync -> outbox row,
rollback on failure, OutboxProcessor (process / retry / dead-letter),
OutboxCleanupService (retention 7 days; pending and dead-letter not deleted).

Catalog: GetProductDetails (Active only; Draft / Inactive / Discontinued /
soft-deleted -> 404), GetProductsWithPagination (Active only; filters —
category, brand, searchTerm, JSONB attributes; pagination; no match -> empty).

Admin: GetProductsForAdmin (all statuses, soft-deleted visible, status filter),
GetProductForEdit (Draft / Active / soft-deleted -> 200; NotFound -> 404),
CreateCategory / CreateBrand (success, duplicate slug / name, validation),
Activate / Deactivate / Discontinue / DeleteProduct (guards, idempotency,
NotFound).

The integration testing infrastructure uses a dedicated test database 
and Respawn for database cleanup.

Run the integration test project:

dotnet test eCommerceOnWeb.Backend.Persistence.IntegrationTests/eCommerceOnWeb.Backend.Persistence.IntegrationTests.csproj

Ensure Docker is running and the test database connection is configured 
before running integration tests.

9. Configuration and Security

Sensitive configuration values must not be committed to source control.

Recommended practices:

Use .NET User Secrets for local development.

Keep actual .env files out of Git.

Do not commit real connection strings, passwords, or API credentials.

StorageSettings:AccessKey and StorageSettings:SecretKey are sensitive — set via User Secrets locally and dedicated configuration in production.

Use separate databases for development and integration testing.

Use dedicated credentials and configuration for production environments.

10. Future Development

Potential development areas include:

Completing PostgreSQL integration test coverage.

Case-insensitive attribute filter — functional index on
lower(attributes -> 'Values' ->> 'Color'); currently exact match, case-sensitive.

Range / comparison operators for numeric attributes (>, >=, <, <=) — separate
query parameter (currently exact match only).

OR semantics for attributes — currently AND (attributes @> contains all keys).

Product variants — multiple Color / Storage / Processor as separate SKU
products, all Active (DNS-style model). ProductSeeder — multiple variants
for portfolio (Samsung / Sony / TestAttributes + Apple variants).

Product groups / siblings navigation (ProductGroupId — optional; ProductDetailsDto
returns siblings; "Other colors / storages" selector on frontend).

Admin Update / Delete for Category and Brand (currently: Create only).

Image naming: ID-based products/{product-id}/{type}-{guid}.{ext} —
stable on rename (currently: GUID-in-name products/{guid}-{name}.{ext}).

Idempotency-Key support for admin operations (retry-safe POST /api/admin/products).

Auth / RBAC / bootstrap admin — JWT / role-based access for Admin API.

Cart and Order aggregates.

Payment processing.

Production monitoring and observability (distributed tracing, dashboards).

11. Project Status

The project is under active development.

The current implementation focuses on the Product aggregate,
application-layer use cases (including Admin API for categories, brands,
products, lifecycle commands, and catalog JSONB attribute filtering),
PostgreSQL persistence, database integrity, reliable domain event delivery
via transactional outbox, and automated testing.

Development seed (Category, Brand, Product, Image) runs only in Development
via ECommerceDbContextSeed.SeedDemoDataAsync; Production relies on Admin API
(POST /api/admin/categories, /brands, /products, /images, /activate).

The architecture and implementation are being developed incrementally,
with an emphasis on practical engineering decisions and maintainable
business logic.
