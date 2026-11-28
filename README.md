# TicketFlowApi

A multi-tenant support ticket API built with **ASP.NET Core 10 (Minimal APIs)**, **PostgreSQL** and **Entity Framework Core**.

Ticket creation goes through an **in-memory queue with a batched background worker**. **Idempotency keys** guarantee that retries and double clicks never create duplicates, and **rate limiting** protects the API from abusive clients. An integration test suite shows the API accepting and persisting **2,000 simultaneous ticket creations** with no errors, duplicates or lost tickets.

## Features

- **Tickets and messages.** Full CRUD, with messages attached to tickets.
- **Multi-tenancy.** Every user belongs to an organization and only sees that organization's tickets. Admins can see every organization.
- **Authentication.** JWT bearer tokens, BCrypt password hashing, and sign-up confirmed by an e-mail code.
- **Async ticket creation.** `POST /tickets` puts the request on a bounded queue and returns `202 Accepted`. A background worker writes tickets to the database in batches.
- **Idempotency.** A required `Idempotency-Key` header, enforced by a unique `(TenantId, IdempotencyKey)` index.
- **Rate limiting.** A per-client limit plus a global concurrency limiter, both configurable, with `Retry-After` on rejections.
- **Developer experience.** OpenAPI with Swagger UI, Docker Compose (API, PostgreSQL and Mailpit), a seed command and an admin CLI.

## Architecture

```
client ──► rate limiter ──► POST /tickets ──► bounded queue ──► worker (batches) ──► PostgreSQL
            │ per client: 120/min   │ validates key     │ capacity 10,000   │ dedupes by (tenant, key)
            │ global: 1,000 running │ 202 Accepted      │ full → 503        │ retries w/ backoff
            │ + 10,000 waiting      │                   │   + Retry-After   │ sets ProcessedAt
            └─► 429 + Retry-After   └─► 200 if the ticket already exists
```

### Ticket creation flow

1. The client sends `POST /tickets` with an `Idempotency-Key` header. A good key is a UUID generated once per user action and reused on every retry of that action.
2. If a ticket with that key already exists in the caller's organization, the API returns **`200 OK`** with that ticket.
3. Otherwise the job goes on the queue and the API returns **`202 Accepted`**. If the queue is full, it returns **`503`** with `Retry-After`.
4. `TicketQueueWorker` reads up to `BatchSize` jobs at a time. It removes duplicates within the batch and jobs whose keys are already in the database, then inserts the rest in one `SaveChanges`. A batch that fails is retried with jittered exponential backoff.

### Idempotency

| Situation | Result |
|---|---|
| No `Idempotency-Key` header | `400 Bad Request` |
| Same key sent several times at once | Exactly **one** ticket is created |
| Same key sent after the ticket was processed | `200 OK` with the existing ticket |
| Same key used by two different organizations | One ticket per organization (keys are scoped per tenant) |

### Rate limiting

There are two limiters, and they are chained:

- **Per client (fixed window).** Each authenticated user (the JWT `sub` claim) can make `PerClientPermitPerMinute` requests per minute. Anonymous callers are grouped by IP. Requests over the limit get `429` with `Retry-After`.
- **Global concurrency limiter.** At most `ConcurrencyLimit` requests run at the same time, and up to `QueueLimit` more wait their turn. Anything beyond that gets `429`.

Message endpoints have an additional, stricter policy of 10 requests per minute per client.

## Project structure

```
src/
  Auth/             current user, admin filter, e-mail verification codes
  Cli/              create-admin command
  Configurations/   service registration (DB, JWT, e-mail, OpenAPI, rate limit, queue)
  Data/             AppDbContext and seed data
  Dtos/             request records
  Endpoints/        Minimal API endpoint groups
  Migrations/       EF Core migrations
  Models/           entities
  Queue/            TicketQueue (bounded Channel) and TicketQueueWorker
tests/
  TicketFlowApi.Tests/   xUnit integration and unit tests (Testcontainers)
```

## Getting started

### Requirements

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Docker](https://docs.docker.com/get-docker/) with Docker Compose. Running locally needs it for PostgreSQL and Mailpit, and the tests need it too.

### 1. Configure environment variables

Create a `.env` file at the repository root:

```env
POSTGRES_PASSWORD=change-me
Jwt__Secret=a-long-random-secret-with-at-least-32-characters
Auth__BcryptCost=12
```

Wrap values that contain spaces or special shell characters in quotes.

### 2. Run with Docker Compose

```bash
docker compose up -d --build
```

| Service | URL |
|---|---|
| API | http://localhost:5235 |
| Swagger UI | http://localhost:5235/swagger |
| Mailpit (sign-up e-mails) | http://localhost:8025 |
| PostgreSQL | `localhost:5433` |

Migrations are applied automatically when the API starts.

### 3. Seed data and create an admin (optional)

```bash
cd src
export ConnectionStrings__Default="Host=localhost;Port=5433;Database=ticketflow;Username=postgres;Password=<POSTGRES_PASSWORD>"

dotnet run -- --seed                                                   # 15 organizations, 300 users, 2,000 tickets
dotnet run -- create-admin --email admin@example.com --password '<password>' --org 1
```

Seeded users have no password. To log in, create an admin, or sign up through `/SendCode` and then `/Register`.

### Running the API outside Docker

Start only the infrastructure, add `ConnectionStrings__Default` (pointing to `localhost:5433`) to your `.env`, and run the API:

```bash
docker compose up -d db mailpit
cd src && dotnet run
```

## Configuration

Every setting can be overridden with an environment variable. Use `__` as the section separator.

| Variable | Default | Description |
|---|---|---|
| `ConnectionStrings__Default` | — | PostgreSQL connection string |
| `Jwt__Secret` | — | HMAC key used to sign JWTs (required) |
| `Auth__BcryptCost` | `12` (compose) | BCrypt work factor |
| `Email__Host` / `Email__Port` | `mailpit` / `1025` | SMTP server for confirmation codes |
| `RateLimit__Enabled` | `true` | Turns the rate limiter on or off |
| `RateLimit__PerClientPermitPerMinute` | `120` | Requests per minute per user |
| `RateLimit__ConcurrencyLimit` | `1000` | Requests running at the same time, across all clients |
| `RateLimit__QueueLimit` | `10000` | Requests waiting for a concurrency slot |
| `Queue__Capacity` | `10000` | Maximum jobs in the ticket queue before it returns `503` |
| `Queue__BatchSize` | `200` | Jobs persisted per database round-trip |
| `Queue__MaxRetries` | `8` | Retries before a batch is dropped |

## API reference

All endpoints except authentication require `Authorization: Bearer <token>`.

### Authentication

| Method | Route | Description |
|---|---|---|
| `POST` | `/SendCode` | Sends a confirmation code to an e-mail address |
| `POST` | `/Register` | Creates the account using the code |
| `POST` | `/Login` | Returns a JWT valid for 15 minutes |
| `POST` | `/UpdateLogin` | Changes the password |

### Tickets

| Method | Route | Description |
|---|---|---|
| `GET` | `/tickets` | Lists tickets visible to the caller |
| `GET` | `/tickets/{id}` | Gets one ticket |
| `POST` | `/tickets` | Queues a new ticket (`Idempotency-Key` header required) |
| `PUT` | `/tickets/{id}` | Updates title, subject and status |
| `DELETE` | `/tickets/{id}` | Deletes a ticket |

```http
POST /tickets
Authorization: Bearer <token>
Idempotency-Key: 3f6c1e0a-6b9e-4a1f-9a49-7f1f0d2b8c11
Content-Type: application/json

{ "title": "Printer is down", "subject": "Hardware" }
```
```http
HTTP/1.1 202 Accepted

{ "idempotencyKey": "3f6c1e0a-6b9e-4a1f-9a49-7f1f0d2b8c11", "status": "queued" }
```

### Messages, users and organizations

| Method | Route | Notes |
|---|---|---|
| `GET` `POST` | `/tickets/{ticketId}/messages` | Messages of a ticket |
| `GET` `PUT` `DELETE` | `/messages/{id}` | A single message |
| `GET` | `/users`, `/users/{id}` | |
| `POST` `PUT` `DELETE` | `/users`, `/users/{id}` | Admin only |
| `PUT` | `/users/{id}/organization` | Assigns a user to an organization (admin only) |
| `GET` `POST` `PUT` `DELETE` | `/organizations`, `/organizations/{id}` | Admin only |
| `GET` | `/internal/queue-stats` | Queue counters (Development only) |

## Tests

The tests run the real API in memory with `WebApplicationFactory`, against a real **PostgreSQL 17** container started by **Testcontainers**. The concurrency tests depend on PostgreSQL's unique index and transaction behaviour, so an in-memory database would not give meaningful results. Rate limit and queue settings are the production defaults.

```bash
# Docker must be running
dotnet test tests/TicketFlowApi.Tests

# with per-test metrics (latency, throughput) printed
dotnet test tests/TicketFlowApi.Tests --logger "console;verbosity=detailed"
```

### What is covered

| Test | What it proves |
|---|---|
| `Post_without_idempotency_key_returns_400` | The idempotency key is mandatory |
| `Post_is_queued_and_persisted_by_the_worker` | `202` is returned and the worker persists the ticket, setting `ProcessedAt` |
| `Retry_after_processing_returns_the_existing_ticket` | A retry returns `200` with the same ticket and no duplicate is created |
| `Same_key_in_different_organizations_creates_one_ticket_each` | Idempotency keys are scoped per tenant |
| `Many_users_creating_tickets_at_once_...` (100 / 500 / 1,000 / 2,000) | Every simultaneous request is accepted and persisted exactly once |
| `Same_request_sent_concurrently_creates_exactly_one_ticket` | 50 simultaneous copies of one request (a "double click") create 1 ticket |
| `A_single_client_above_its_limit_is_throttled_...` | An abusive client gets `429` while other users are unaffected |
| `Full_queue_rejects_new_jobs_instead_of_growing` | The queue is bounded, so it rejects new jobs instead of growing without limit |
| `Concurrent_producers_never_exceed_capacity` | 5,000 concurrent producers against capacity 1,000: exactly 1,000 accepted |

### Results

All requests are fired at the same instant, one per user, and each user belongs to the same organization. The tests ran on an 8-core machine with 7 GB of RAM, with the API and PostgreSQL on the same host.

| Simultaneous users | Accepted | p50 | p95 | p99 | Throughput | Persisted | Duplicates |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 100 | 100 (100%) | 40 ms | 43 ms | 43 ms | 2,279 req/s | 100 | 0 |
| 500 | 500 (100%) | 210 ms | 228 ms | 237 ms | 2,064 req/s | 500 | 0 |
| 1,000 | 1,000 (100%) | 470 ms | 512 ms | 513 ms | 1,875 req/s | 1,000 | 0 |
| 2,000 | 2,000 (100%) | 850 ms | 1,083 ms | 1,085 ms | 1,774 req/s | 2,000 | 0 |

Other results:

- **Double click:** 50 identical simultaneous requests produced 1 ticket.
- **Abusive client:** with a limit of 120 requests per minute, a client firing 150 requests at once got 120 × `202` and 30 × `429`. Another user's request in the same moment was accepted.
- **Full test suite:** 12 of 12 tests passed.

### Finding: tuning the global limiter

The first run used the previous limits (`ConcurrencyLimit = 100`, `QueueLimit = 500`). It accepted at most **600 simultaneous requests**: 1,000 users got 400 × `429`, and 2,000 users got 1,400 × `429`. The application itself was not the bottleneck. Every accepted request was persisted correctly, and the tests with 100 and 500 users passed.

Because the queue makes each request cheap (validate, look up the key, enqueue), the concurrency limit was raised to **1,000**, with **10,000** waiting slots, matching the queue capacity. With those limits, all 2,000 simultaneous requests were accepted. The per-client limit (120/min) was not changed, so abusive clients are still throttled.

| Limits | 1,000 users | 2,000 users |
|---|---:|---:|
| Concurrency 100 + 500 waiting | 600 accepted / 400 × `429` | 600 accepted / 1,400 × `429` |
| **Concurrency 1,000 + 10,000 waiting** | **1,000 accepted** | **2,000 accepted** |

## Known limitations and next steps

- **The queue lives in memory.** If the process stops, jobs that were accepted (`202`) but not yet persisted are lost, and the queue cannot be shared by several API instances. The natural next step is a durable broker such as RabbitMQ or SQS, or the transactional outbox pattern.
- **Rate limit counters are per instance.** With several replicas, each one enforces its own limit. A distributed store such as Redis, or limiting at the gateway, would solve this.
- **Database connections.** Npgsql's default pool size (100) equals PostgreSQL's default `max_connections` (100). Running more than one instance requires setting `Maximum Pool Size` or raising `max_connections`.
- **Flaky throttling test.** `A_single_client_above_its_limit_is_throttled_...` has occasionally accepted fewer than 120 requests when it ran right after another concurrency test. The extra rejections came from the per-client limiter. The cause has not been investigated yet.
