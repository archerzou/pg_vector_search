# PgVector Articles — Semantic Search with .NET Aspire

A minimal .NET 10 web API that demonstrates **semantic similarity search** over blog articles using [pgvector](https://github.com/pgvector/pgvector), [Ollama](https://ollama.com/), and [.NET Aspire](https://learn.microsoft.com/en-us/dotnet/aspire/get-started/aspire-overview).

Articles are fetched from a blog sitemap, embedded via a locally-running Ollama model (`qwen3-embedding:0.6b`), stored in PostgreSQL with vector support, and queried using cosine distance.

---

## Architecture

```
.NET Aspire AppHost
├── ollama              (qwen3-embedding:0.6b — local embedding model)
├── postgres:6432       (pgvector/pgvector:pg17 — vector-enabled PostgreSQL)
└── pgvector-articles   (ASP.NET Core Minimal API)
```

---

## Prerequisites

| Requirement | Version |
|---|---|
| .NET SDK | 10.0+ |
| Docker Desktop | Latest |
| Ollama | Latest (GPU optional) |

> Docker must be running before starting the AppHost. The Ollama and PostgreSQL containers are started automatically by Aspire.

---

## Getting Started

### 1. Clone the repository

```bash
git clone <repository-url>
cd PgVector
```

### 2. Run the Aspire AppHost

```bash
dotnet run --project PgVector.Articles.AppHost
```

Aspire will:
- Pull and start the `pgvector/pgvector:pg17` container on port `6432`
- Pull and start Ollama and download the `qwen3-embedding:0.6b` model
- Start the `pgvector-articles` API

Open the **Aspire Dashboard** at `https://localhost:15888` to monitor resources, logs, and traces.

### 3. Initialize the database

```http
POST http://localhost:5001/init
```

This creates the `articles` table and an HNSW index on the `embedding` column.

### 4. Generate embeddings

```http
POST http://localhost:5001/embeddings/generate
```

Reads URLs from `sitemap_urls.txt`, fetches each article's content, generates a 1024-dimension embedding via Ollama, and inserts the result into PostgreSQL.

### 5. Search articles

```http
GET http://localhost:5001/search?query=I want to learn about RabbitMQ&limit=5
```

Returns the top-N semantically similar articles ranked by cosine distance.

---

## API Reference

| Method | Endpoint | Description |
|--------|----------|-------------|
| `POST` | `/init` | Create the `articles` table and HNSW vector index |
| `POST` | `/embeddings/generate` | Embed all URLs in `sitemap_urls.txt` and store in PostgreSQL |
| `GET` | `/search?query=...&limit=N` | Return top-N articles by cosine similarity |

### Example response — `/search`

```json
{
  "query": "I want to learn about RabbitMQ",
  "results": [
    {
      "title": "Event-Driven Architecture in .NET with RabbitMQ",
      "url": "https://www.milanjovanovic.tech/blog/event-driven-architecture-in-dotnet-with-rabbitmq",
      "distance": 0.47016143955054746
    },
    {
      "title": "Using MassTransit with RabbitMQ and Azure Service Bus",
      "url": "https://www.milanjovanovic.tech/blog/using-masstransit-with-rabbitmq-and-azure-service-bus",
      "distance": 0.5254770830556972
    }
  ]
}
```

---

## Screenshots

### Semantic Search via API

Search results returned from a natural language query, ranked by cosine distance:

![Search API](screenshots/search_api.png)

### Distributed Trace in Aspire Dashboard

OpenTelemetry trace showing the full request span — Ollama embedding call followed by the PostgreSQL vector query:

![Aspire Query Trace](screenshots/aspire_query.png)

---

## Database Connection (pgAdmin)

| Parameter | Value |
|-----------|-------|
| Host | `localhost` |
| Port | `6432` |
| Database | `articles` |
| Username | `postgres` |
| Password | See Aspire Dashboard → `postgres` resource → connection string |

---

## Project Structure

```
PgVector/
├── PgVector.Articles.AppHost/      # Aspire orchestration
│   └── AppHost.cs
├── PgVector.Articles/              # Minimal API
│   ├── Program.cs                  # Endpoint definitions
│   ├── BlogService.cs              # HTML scraping via HtmlAgilityPack
│   └── sitemap_urls.txt            # List of article URLs to index
└── PgVector.Articles.ServiceDefaults/
```

## Key Dependencies

| Package | Purpose |
|---|---|
| `Aspire.Npgsql` | Aspire-integrated Npgsql data source |
| `Pgvector.Dapper` | pgvector type handler for Dapper |
| `CommunityToolkit.Aspire.OllamaSharp` | Ollama embedding generator |
| `HtmlAgilityPack` | Article content extraction |
| `Aspire.Hosting.PostgreSQL` | PostgreSQL container orchestration |
