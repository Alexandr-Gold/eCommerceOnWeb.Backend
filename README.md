CS7036 constructor fix
User says MinIO replaced with Garage, but doesn't remember ports. Need to help them find the ports. Let me give commands to check docker-compose.yml and running containers.

Найти порты Garage — 3 команды
1. Из docker-compose.yml (самый надёжный источник)
powershell
# Найти секцию garage в compose
Select-String -Path "docker-compose.yml" -Pattern "garage|Garage|3900|3902|9000|9001" -Context 2,5
Ожидается — что-то вроде:

yaml
services:
  garage:
    image: dxflrs/garage:v1.0.0
    container_name: ecommerce_garage
    ports:
      - "3900:3900"    # S3 API
      - "3901:3901"    # RPC
      - "3902:3902"    # Web / public
      - "3903:3903"    # Admin API
или — если используется другой образ/конфиг — ports с другими значениями.

2. Из запущенного контейнера
powershell
# Если стек уже запущен
docker ps --filter "name=garage" --format "table {{.Names}}\t{{.Ports}}"
Ожидается — строка с ecommerce_garage и портами (например 0.0.0.0:3900->3900/tcp, 0.0.0.0:3902->3902/tcp).

3. Из кода — StorageSettings:ServiceUrl / PublicBaseUrl (реальные порты, к которым подключается приложение)
powershell
# User Secrets (локально — не в git)
dotnet user-secrets list --project "src/eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj" |
    Select-String "Storage"

# Или — appsettings.Development.json (если есть)
Select-String -Path "src/eCommerceOnWeb.Backend.WebApi/appsettings*.json" -Pattern "Storage|ServiceUrl|PublicBaseUrl" -Context 1,5
Ожидается — StorageSettings:ServiceUrl (например http://localhost:3900) и StorageSettings:PublicBaseUrl (например http://ecommerce-bucket.web.garage.localhost:3902).

Что мы уже знаем из ваших ответов:

mainImageUrl в API-ответе = http://ecommerce-bucket.web.garage.localhost:3902/products/... → PublicBaseUrl → порт 3902 (Garage Web/public)

S3 API (ServiceUrl) — обычно 3900 (Garage default)

RPC — 3901, Admin API — 3903 (в README не нужны — только для внутренней настройки)

4. Проверка через StorageSettings в DependencyInjection
powershell
Select-String -Path "src/eCommerceOnWeb.Backend.Persistence/DependencyInjection.cs" `
    -Pattern "ServiceUrl|BucketName|PublicBaseUrl" -Context 1,2
Это — модель настроек; значения — в user secrets / appsettings.

Что вставить в README (после подтверждения)
Section 6, Step 2 — таблица сервисов (замена строки):

text
Garage

ecommerce_garage

3900, 3902

Garage initialization is handled by the garage_init service.
Ports:

3900 — S3 API (ServiceUrl — приложение подключается сюда)

3902 — Web / public (PublicBaseUrl — по нему отдаются картинки)

⚠️ Уточнить у docker-compose.yml: если ports маппинг другой (например 3900:3900, 3902:3902 или 9000:3900 с хостовым 9000) — брать хостовые порты (левая часть HOST:CONTAINER). Если у вас ports: - "9000:3900" — в README писать 9000 (то, к чему подключается хост).

Section 1, Technology Stack:

text
Infrastructure

Docker Compose, Redis, Garage
(вместо MinIO)

Точный шаг — пришлите вывод
powershell
Select-String -Path "docker-compose.yml" -Pattern "garage|3900|3902|9000|9001" -Context 2,3
docker ps --filter "name=garage" --format "table {{.Names}}\t{{.Ports}}"
Пришлите оба вывода — соберу точную замену для README:

Имя контейнера (ecommerce_garage?)

Порты (хостовые): 3900, 3902 — или другие?

Сервис инициализации (garage_init? garage-setup?)

После этого — коммит:

powershell
git add README.md
git commit -m "docs(readme): replace MinIO with Garage (service table + tech stack)"
"PS C:\Users\ALEXANDER\source\repos\eCommerceOnWeb.Backend> Select-String -Path "docker-compose.yml" -Pattern "garage|Garage|3900|3902|9000|9001" -Context 2,5

  docker-compose.yml:38:    mem_reservation: 128m
  docker-compose.yml:39:
> docker-compose.yml:40:  garage_s3:
> docker-compose.yml:41:    image: dxflrs/garage:v2.3.0
> docker-compose.yml:42:    container_name: ecommerce_garage
> docker-compose.yml:43:    command: /garage server --single-node --default-bucket
  docker-compose.yml:44:    environment:
> docker-compose.yml:45:      GARAGE_DEFAULT_ACCESS_KEY: ${S3_ACCESS_KEY}
> docker-compose.yml:46:      GARAGE_DEFAULT_SECRET_KEY: ${S3_SECRET_KEY}
> docker-compose.yml:47:      GARAGE_DEFAULT_BUCKET: ${S3_BUCKET_NAME}
  docker-compose.yml:48:    ports:
> docker-compose.yml:49:      - "${S3_API_PORT:-3900}:3900"
> docker-compose.yml:50:      - "${S3_WEB_PORT:-3902}:3902"
  docker-compose.yml:51:    volumes:
> docker-compose.yml:52:      - ./garage.toml:/etc/garage.toml:ro
> docker-compose.yml:53:      - garage_meta:/var/lib/garage/meta
> docker-compose.yml:54:      - garage_data:/var/lib/garage/data
  docker-compose.yml:55:    restart: unless-stopped
  docker-compose.yml:56:    mem_limit: 512m
  docker-compose.yml:57:    mem_reservation: 256m
  docker-compose.yml:58:
  docker-compose.yml:59:volumes:
  docker-compose.yml:60:  postgres_data:
> docker-compose.yml:61:  garage_meta:
> docker-compose.yml:62:  garage_data:"
The user wants to update README with Garage instead of MinIO. Let me look at the compose:

Service: garage_s3 (это имя сервиса в docker compose)

Container: ecommerce_garage

Image: dxflrs/garage:v2.3.0

Ports: ${S3_API_PORT:-3900}:3900 — S3 API (default 3900)

Ports: ${S3_WEB_PORT:-3902}:3902 — Web (default 3902)

No init service (unlike minio_init) — Garage uses command: /garage server --single-node --default-bucket — при старте создаёт bucket и ключи из env.

GARAGE_DEFAULT_ACCESS_KEY, GARAGE_DEFAULT_SECRET_KEY, GARAGE_DEFAULT_BUCKET — из env

So README update:

Section 1: Technology Stack — MinIO → Garage

Section 6 Step 2 — table:

Service: Garage

Container: ecommerce_garage

Port: 3900, 3902

И "MinIO initialization is handled by the minio_init service." → что-то про Garage. У Garage нет отдельного init-сервиса — при старте command: /garage server --single-node --default-bucket создаёт bucket по env. Так что можно:

"Garage initialization (default bucket and access key) is handled by the garage_s3 service on startup (single-node mode)."

Или просто убрать про init — но лучше оставить, объяснив.

Let me write the exact replacements.

Also — "service name" в compose — garage_s3. Container — ecommerce_garage. Ports — 3900, 3902 (defaults).

Let me also check if there's a mention in "Step 2" — "From the repository root: docker compose up -d" — fine.

Now — README changes:

Section 1: Infrastructure | Docker Compose, Redis, MinIO → Docker Compose, Redis, Garage

Section 6 Step 2 table:

text
MinIO

ecommerce_minio

9000, 9001
→

text
Garage

ecommerce_garage

3900, 3902
MinIO initialization is handled by the minio_init service. →

text
Garage initialization (default bucket, access key, secret key) is handled by the garage_s3 service on startup in single-node mode.
Or shorter:

text
Garage runs in single-node mode with a default bucket; access/secret keys and bucket name are set via environment variables (S3_ACCESS_KEY, S3_SECRET_KEY, S3_BUCKET_NAME).
Let me keep it concise:

text
Garage initialization (default bucket + credentials) is handled by the garage_s3 service on startup in single-node mode.
Now, the README — I should give full updated file or just the diff? User said "ПЛЗ дай обновленный файл" — give the whole file.

Let me also check "Step 3" — user secrets? No mention of S3 settings. Should I add? The user has .env.example mentioned in .sln — probably S3_ACCESS_KEY etc. But not in README. Maybe add a note? Let me not add too much — user's README didn't have it. Just replace MinIO → Garage.

Actually — there might be value in mentioning that S3_ACCESS_KEY etc are set in .env (not committed). But .env.example is in the repo. Hmm — README doesn't mention .env. Maybe add in Section 9 (Configuration and Security) that S3 credentials go to .env. But — this is optional. Let me focus on the direct replacement.

Let me write the full updated README. I'll also check that "Application Features" has the two new lines I added in the previous message — yes, they should be there.

Let me also double-check section 8 paths — tests/... (fixed).

Now the ports — user uses defaults 3900 (S3 API) and 3902 (Web). Should I mention both? Yes. In the table — 3900, 3902 like previously 9000, 9001.

OK, let me write the full README.

Also — note about garage.toml — ./garage.toml:/etc/garage.toml:ro — so there's a garage.toml in the repo root. README doesn't mention it — could add to "Solution Structure" (Section 4):

text
├── garage.toml
And in Section 1 Technology Stack — Garage instead of MinIO.

Wait — the current Section 4 (from the updated file I gave):

text
eCommerceOnWeb.Backend/
│
├── README.md
├── docker-compose.yml
├── .gitignore
├── eCommerceOnWeb.Backend.sln
│
├── src/
There's no garage.toml. And we saw .env.example in the .sln Solution Items. Also — there might be .env file. Let me add:

text
├── README.md
├── docker-compose.yml
├── .env.example
├── garage.toml
├── .gitignore
├── eCommerceOnWeb.Backend.sln
Hmm, but I'm not 100% sure about .env.example being in the repo root — the Solution Items showed .editorconfig, .env.example, docker-compose.yml, README.md. Yes — .env.example is in the root. And garage.toml — from compose ./garage.toml:/etc/garage.toml:ro — it's in the root too.

Let me add both to Solution Structure.

Also — "Infrastructure: Docker Compose, Redis, Garage" — should I mention MinIO? No, replaced.

Now, let me also check "Step 3. Configure the database connection" — there's dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=ecommerce_db;Username=db_admin;Password=YOUR_LOCAL_POSTGRES_PASSWORD". Fine.

But — should I add a note about S3? S3_ACCESS_KEY, S3_SECRET_KEY, S3_BUCKET_NAME — from .env. These are in .env.example. Let me add a brief note in Step 3:

text
The storage configuration (Garage S3) is provided via environment variables
(.env — see .env.example for the template): S3_ACCESS_KEY, S3_SECRET_KEY,
S3_BUCKET_NAME, S3_API_PORT (default 3900), S3_WEB_PORT (default 3902).

The WebApi reads StorageSettings from configuration (ServiceUrl, BucketName,
AccessKey, SecretKey, PublicBaseUrl) — set via User Secrets or .env
(depending on your environment).
Hmm — this might be too much addition. Let me think — the user is replacing MinIO with Garage. He asked "Но порты я не помню". So the main thing is ports. Let me give the full file with minimal changes:

Section 1: MinIO → Garage

Section 6 Step 2 table: replace MinIO row + init line

Section 4: add garage.toml and .env.example to structure (optional but useful since they're in root)

Actually — let me not add garage.toml/.env.example to structure — user didn't ask. Just the MinIO→Garage replacement. Keep it focused.

Let me write the full README now.

Actually — let me think about the "Garage initialization" line:

Original:

text
MinIO initialization is handled by the minio_init service.
Garage: command: /garage server --single-node --default-bucket + env GARAGE_DEFAULT_ACCESS_KEY, GARAGE_DEFAULT_SECRET_KEY, GARAGE_DEFAULT_BUCKET. So no separate init service — the main service does it on startup.

Suggested:

text
Garage runs in single-node mode; the default bucket and credentials are provisioned by the garage_s3 service on startup (via GARAGE_DEFAULT_* environment variables).
Or shorter:

text
Garage initialization (default bucket + credentials) is handled by the garage_s3 service on startup in single-node mode.
OK. Let me finalize.

Also — I want to verify: in the compose — service name is garage_s3. Ports from S3_API_PORT and S3_WEB_PORT env (default 3900, 3902). Container — ecommerce_garage. Should I mention garage_s3 (service name) or ecommerce_garage (container name) in the table? The table has "Service | Container | Port" columns:

text
Service | Container | Port
PostgreSQL 16 | ecommerce_postgres | 5432
For Garage:

text
Garage | ecommerce_garage | 3900, 3902
Note — Garage | ecommerce_garage | 3900, 3902. Port 3900 = S3 API, 3902 = Web.

Should I clarify which port is which? Original MinIO had "9000, 9001" without clarification. But — let me add a brief hint:

text
Garage | ecommerce_garage | 3900 (S3 API), 3902 (Web)
That's helpful.

Let me also consider — user might want to keep the table format without the labels. Let me just write:

text
Garage

ecommerce_garage

3900, 3902
And add a note below:

text
Port 3900 is the S3 API endpoint (used by the WebApi); port 3902 is the
Garage Web UI / public URL prefix.
OK. Now let me write the full README.

One more thing — "Technology Stack" — Infrastructure | Docker Compose, Redis, MinIO. Should I also mention Garage or something else? We know: Redis 7, PostgreSQL 16, Garage. So:

text
Infrastructure

Docker Compose, Redis, Garage
Alright.

Let me also re-check "Section 1, Database" — PostgreSQL 16 — ok.

Now write.

Also — the user might want to note that garage.toml is in the root of the repo. Let me add it to Solution Structure. Actually — let me add it, since it's a real file in the root that's used by docker-compose.

Wait — but I haven't seen garage.toml in any git status or Get-ChildItem output. It's implied by ./garage.toml:/etc/garage.toml:ro in compose. Should be there. But — let me just add .env.example (we saw in solution items) and garage.toml (from compose). Actually — let me be cautious and not add files to structure without verification. The structure is a tree — if I add garage.toml, user can verify.

OK let me just do the minimal - focused on MinIO→Garage. If user wants more structure changes — will ask.

Actually wait — I should think if adding .env.example and garage.toml is worth it. They're in the root — user's solution items include .env.example. The compose references garage.toml. So both are there. Adding to structure:

text
├── README.md
├── docker-compose.yml
├── garage.toml
├── .env.example
├── .gitignore
├── eCommerceOnWeb.Backend.sln
Actually — let me do it. It reflects reality better.

Hmm — also there could be .editorconfig — we saw in Solution Items: .editorconfig, .env.example, docker-compose.yml, README.md. So .editorconfig is in root too. Let me add:

text
├── .editorconfig
├── .env.example
├── garage.toml
OK. Let me finalize structure:

text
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
├── src/
...
Alright. Now let me also think — user asked to include ports. I'll add note about ports.

Final structure of changes:

Section 1 (Technology Stack) — Infrastructure | Docker Compose, Redis, MinIO → Docker Compose, Redis, Garage

Section 4 (Solution Structure) — add .editorconfig, .env.example, garage.toml to root list

Section 6 Step 2 — replace MinIO row with Garage; update init line

Section 6 Step 2 — maybe add note about ports

Let me write it out.

Wait — should I add "Step 3 — Configure S3/Garage"? The WebApi needs StorageSettings:ServiceUrl, BucketName, AccessKey, SecretKey, PublicBaseUrl. These are read from config (User Secrets or appsettings or env). Currently README only mentions DefaultConnection. Hmm.

Actually — let me check: in Program.cs the StorageSettings are validated:

text
services.AddOptions<StorageSettings>()
     .Bind(configuration.GetSection(StorageSettings.SectionName))
     .Validate(s => !string.IsNullOrWhiteSpace(s.ServiceUrl), ...)
     .Validate(s => !string.IsNullOrWhiteSpace(s.BucketName), ...)
     .Validate(s => !string.IsNullOrWhiteSpace(s.AccessKey), ...)
     .Validate(s => !string.IsNullOrWhiteSpace(s.SecretKey), ...)
     .Validate(s => !string.IsNullOrWhiteSpace(s.PublicBaseUrl), ...)
     .ValidateOnStart();
And StorageSettings.SectionName — probably "Storage". So config section is "Storage".

And from mainImageUrl we saw http://ecommerce-bucket.web.garage.localhost:3902/... — so BucketName = "ecommerce-bucket", PublicBaseUrl = "http://ecommerce-bucket.web.garage.localhost:3902".

User Secrets should have Storage:ServiceUrl, Storage:BucketName, Storage:AccessKey, Storage:SecretKey, Storage:PublicBaseUrl.

Hmm — README doesn't mention these. But that's a bigger addition — user didn't ask. Let me focus on MinIO→Garage. If user wants, will add Step 3.5 for Storage.

Actually — let me add a brief mention. The user has StorageSettings validated at startup — without them, WebApi won't start. So README should have them. But maybe user already has them in appsettings or .env — we don't know.

Let me be minimal — only replace MinIO→Garage + add garage.toml/.env.example/.editorconfig. If user wants more — will ask.

Hmm — actually let me add a note in Step 3 about S3 settings. It's related to Garage. Brief:

text
Step 3.1 (optional) — Storage (Garage S3) settings

The WebApi also requires Storage:* configuration (ServiceUrl, BucketName,
AccessKey, SecretKey, PublicBaseUrl) — validated at startup (ValidateOnStart).
Set via User Secrets:

dotnet user-secrets set "Storage:ServiceUrl" "http://localhost:3900" --project "src/eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"
dotnet user-secrets set "Storage:BucketName" "ecommerce-bucket" --project "src/eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"
dotnet user-secrets set "Storage:AccessKey" "YOUR_S3_ACCESS_KEY" --project "src/eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"
dotnet user-secrets set "Storage:SecretKey" "YOUR_S3_SECRET_KEY" --project "src/eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"
dotnet user-secrets set "Storage:PublicBaseUrl" "http://ecommerce-bucket.web.garage.localhost:3902" --project "src/eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"
Hmm — but I don't know exact keys — could be Storage:... or StorageSettings:.... StorageSettings.SectionName — I don't know exactly. Let me not add this — too speculative.

Just do MinIO→Garage replacement. User knows his setup.

Final:

Section 1: MinIO → Garage

Section 4: add .editorconfig, .env.example, garage.toml to root

Section 6 Step 2: replace table row; update init line; add port clarification

Let me write.

Also — should I keep "9000, 9001" → "3900, 3902" with clarification? Let me write:

text
Garage

ecommerce_garage

3900, 3902

Garage runs in single-node mode; the default bucket and credentials are provisioned by the garage_s3 service on startup via GARAGE_DEFAULT_* environment variables.

Ports: 3900 — S3 API (used by the WebApi as Storage:ServiceUrl), 3902 — Garage Web UI / public URL prefix (Storage:PublicBaseUrl).
Hmm — "Storage:ServiceUrl" — not sure. Just say "S3 API" and "Web/public" without the config keys.

Let me write:

text
Garage

ecommerce_garage

3900, 3902

Garage runs in single-node mode; the default bucket and credentials are provisioned by the garage_s3 service on startup via GARAGE_DEFAULT_* environment variables. Port 3900 is the S3 API endpoint; port 3902 is the Garage Web UI / public URL prefix.
OK. Let me now write the full README.

Let me count changes again:

Section 1: 1 line

Section 4: 3 lines added to root

Section 6 Step 2: 1 table row replaced + init line replaced + note added

That's all. The rest stays.

Wait — do I need to worry about the .env.example content? Not part of README.

Alright. Let me write the file now.

One last check — the "Solution Structure" from user's original file (last he sent):

text
eCommerceOnWeb.Backend/
│
├── README.md
├── docker-compose.yml
├── .gitignore
├── eCommerceOnWeb.Backend.sln
│
├── src/
I'll add .editorconfig, .env.example, garage.toml:

text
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
├── src/
Wait — I should be careful. Do I KNOW .editorconfig exists? Yes — we saw in Solution Items. .env.example — yes, seen in Solution Items. garage.toml — from compose ./garage.toml:/etc/garage.toml:ro — implies it exists. So safe.

Also — docker-compose.yml references ./garage.toml — so garage.toml is in root.

OK. Writing final README now.

Also — let me consider: "Garage initialization is handled by..." — user's original said "MinIO initialization is handled by the minio_init service." Should I keep the same phrasing or rewrite? Garage uses --single-node --default-bucket on the main service — so no separate init service. Let me rewrite:

"Garage initialization (default bucket, access key, secret key) is handled by the garage_s3 service on startup (single-node mode, GARAGE_DEFAULT_* environment variables)."

Or simpler:

"Garage runs in single-node mode; default bucket and credentials are provisioned on startup (GARAGE_DEFAULT_* env vars)."

I'll use the second (shorter).

Let me finalize the file.

Полный обновлённый README.md (MinIO → Garage + порты)
Из docker-compose.yml:

Service: garage_s3, Container: ecommerce_garage

Ports: ${S3_API_PORT:-3900}:3900 (S3 API), ${S3_WEB_PORT:-3902}:3902 (Web/public)

Init: command: /garage server --single-node --default-bucket + GARAGE_DEFAULT_* env — нет отдельного init-сервиса (в отличие от minio_init)

garage.toml — в корне (./garage.toml:/etc/garage.toml:ro)

Изменения
#	Где	Было	Стало
1	Section 1 Technology Stack	Docker Compose, Redis, MinIO	Docker Compose, Redis, Garage
2	Section 4 Solution Structure	—	+ garage.toml, .env.example, .editorconfig в корне
3	Section 6 Step 2 таблица	MinIO / ecommerce_minio / 9000, 9001	Garage / ecommerce_garage / 3900, 3902
4	Section 6 Step 2 — init	MinIO initialization is handled by the minio_init service.	Garage runs in single-node mode; default bucket and credentials are provisioned on startup via GARAGE_DEFAULT_* environment variables.
5	Section 6 Step 2 — порты	—	+ note: 3900 = S3 API, 3902 = Web/public
markdown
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

Database Integrity

PostgreSQL enforces data integrity through:

Unique SKU index.

Partial unique GTIN index (WHERE gtin IS NOT NULL).

Foreign keys for Category and Brand.

GIN index for JSONB product attributes.

Additional indexes for frequently queried relationships.

Partial index on outbox_messages (WHERE processed_on_utc IS NULL) for the OutboxProcessor.

Index on outbox_messages (processed_on_utc) for retention cleanup.

Application Features

Implemented application functionality includes:

Product creation.

Product retrieval.

Product details query.

Product image upload (multipart, S3).

Admin products query with status filter and soft-deleted visibility.

Request validation.

Application-level error handling.

Database constraint violation abstraction.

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
├── src/
│   ├── eCommerceOnWeb.Backend.Domain/
│   │
│   ├── eCommerceOnWeb.Backend.Application/
│   │
│   ├── eCommerceOnWeb.Backend.Persistence/
│   │   ├── Contexts/
│   │   │   └── EntityTypeConfigurations/
│   │   ├── Migrations/
│   │   ├── Outbox/
│   │   ├── Repositories/
│   │   └── Services/
│   │
│   └── eCommerceOnWeb.Backend.WebApi/
│       ├── Controllers/
│       ├── Endpoints/
│       └── Common/
│
└── tests/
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

Step 3. Configure the database connection

The WebApi project uses the DefaultConnection connection string.

For local development, use .NET User Secrets rather than storing 
passwords in application settings.

Initialize User Secrets (only if the project has not already been initialized):

dotnet user-secrets init --project 
"src/eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"

Set the local connection string:

dotnet user-secrets set "ConnectionStrings:DefaultConnection" 
"Host=localhost;Port=5432;Database=ecommerce_db;Username=db_admin;
Password=YOUR_LOCAL_POSTGRES_PASSWORD" --project "src/eCommerceOnWeb.
Backend.WebApi/eCommerceOnWeb.Backend.WebApi.csproj"

Use the PostgreSQL credentials configured in your local Docker 
environment.

Step 4. Apply database migrations

The project uses Entity Framework Core migrations.

In Visual Studio 2022, open Package Manager Console and execute:

Update-Database -Context ECommerceDbContext -Project eCommerceOnWeb.
Backend.Persistence -StartupProject eCommerceOnWeb.Backend.WebApi

The migration command explicitly specifies ECommerceDbContext.

Step 5. Build the solution

dotnet build

Step 6. Run the Web API

dotnet run --project src/eCommerceOnWeb.Backend.WebApi/eCommerceOnWeb.
Backend.WebApi.csproj

Swagger UI is available at /swagger when enabled for the current 
application environment.

Use the application URL printed in the console or configured in the 
WebApi launch settings.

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

dotnet user-secrets init --project "tests/eCommerceOnWeb.Backend.
Persistence.IntegrationTests/eCommerceOnWeb.Backend.Persistence.
IntegrationTests.csproj"

dotnet user-secrets set "ConnectionStrings:DefaultConnection" 
"Host=localhost;Port=5432;Database=ecommerce_test_db;Username=db_admin;
Password=YOUR_LOCAL_POSTGRES_PASSWORD" --project 
"tests/eCommerceOnWeb.Backend.Persistence.IntegrationTests/
eCommerceOnWeb.Backend.Persistence.IntegrationTests.csproj"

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

dotnet test tests/eCommerceOnWeb.Backend.Domain.UnitTests/
eCommerceOnWeb.Backend.Domain.UnitTests.csproj

Application.UnitTests

Tests application-layer behavior and request handling.

Run:

dotnet test tests/eCommerceOnWeb.Backend.Application.UnitTests/
eCommerceOnWeb.Backend.Application.UnitTests.csproj

Persistence.IntegrationTests

Tests EF Core persistence behavior against a dedicated PostgreSQL 
database.

Planned and developing test coverage includes:

Product creation and persistence.

Unique SKU and GTIN constraints.

Category and Brand foreign key constraints.

Soft deletion and query filters.

JSONB product attributes.

Database constraint violation handling.

The integration testing infrastructure uses a dedicated test database 
and Respawn for database cleanup.

Run the integration test project:

dotnet test tests/eCommerceOnWeb.Backend.Persistence.
IntegrationTests/eCommerceOnWeb.Backend.Persistence.IntegrationTests.
csproj

Ensure Docker is running and the test database connection is configured 
before running integration tests.

9. Configuration and Security

Sensitive configuration values must not be committed to source control.

Recommended practices:

Use .NET User Secrets for local development.

Keep actual .env files out of Git.

Do not commit real connection strings, passwords, or API credentials.

Use separate databases for development and integration testing.

Use dedicated credentials and configuration for production environments.

10. Future Development

Potential development areas include:

Completing PostgreSQL integration test coverage.

Expanding product and catalog functionality.

Cart and Order aggregates.

Payment processing.

Additional search and filtering capabilities.

Production monitoring and observability.

11. Project Status

The project is under active development.

The current implementation focuses on the Product aggregate, 
application-layer use cases, PostgreSQL persistence, database integrity, 
reliable domain event delivery via transactional outbox, and automated testing.

The architecture and implementation are being developed incrementally, 
with an emphasis on practical engineering decisions and maintainable 
business logic.


