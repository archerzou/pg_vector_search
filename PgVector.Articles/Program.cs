using Dapper;
using Microsoft.Extensions.AI;
using Npgsql;
using Pgvector;
using Pgvector.Dapper;
using PgVector.Articles;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddHttpClient<BlogService>();

builder.AddOllamaApiClient("ollama-qwen3-embedding")
    .AddEmbeddingGenerator();

builder.AddNpgsqlDataSource("articles", configureDataSourceBuilder: b =>
{
    b.UseVector();
});

SqlMapper.AddTypeHandler(new VectorTypeHandler());

var app = builder.Build();

app.MapDefaultEndpoints();

// 1. Initialize the database schema
app.MapPost("/init", async (NpgsqlDataSource dataSource) =>
{
    await using var conn = await dataSource.OpenConnectionAsync();

    await using var enableExt = new NpgsqlCommand(
        "CREATE EXTENSION IF NOT EXISTS vector", conn);
    await enableExt.ExecuteNonQueryAsync();

    conn.ReloadTypes();

    await conn.ExecuteAsync(
        """
        CREATE TABLE IF NOT EXISTS articles (
            id SERIAL PRIMARY KEY,
            url TEXT NOT NULL,
            title TEXT NOT NULL,
            embedding vector(1024) NOT NULL
        )
        """);

    await conn.ExecuteAsync(
        """
        CREATE INDEX IF NOT EXISTS articles_embedding_idx
        ON articles USING hnsw (embedding vector_cosine_ops)
        """);

    return Results.Ok("Database initialized with pgvector extension and articles table.");
});

// 2. Generate embeddings for all articles and store them in Postgres
app.MapPost("/embeddings/generate", async (
    BlogService blogService,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    NpgsqlDataSource dataSource,
    ILogger<Program> logger) =>
{
    await using var conn = await dataSource.OpenConnectionAsync();
    conn.ReloadTypes();

    int count = 0;

    foreach (var articleUrl in File.ReadAllLines("sitemap_urls.txt"))
    {
        try
        {
            var (title, content) = await blogService.GetTitleAndContentAsync(articleUrl);

            var embedding = await embeddingGenerator.GenerateAsync(content);

            await conn.ExecuteAsync(
                "INSERT INTO articles (url, title, embedding) VALUES (@url, @title, @embedding)",
                new
                {
                    url = articleUrl,
                    title,
                    embedding = new Vector(embedding.Vector.ToArray())
                });

            count++;
            logger.LogInformation("Processed ({Count}): {Url}", count, articleUrl);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to process {Url}", articleUrl);
        }
    }

    return Results.Ok(new { processed = count });
});

// 3. Perform a similarity search using cosine distance
app.MapGet("/search", async (
    string query,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    NpgsqlDataSource dataSource,
    int limit = 5) =>
{
    var searchEmbedding = await embeddingGenerator.GenerateAsync(query);

    await using var con = await dataSource.OpenConnectionAsync();
    con.ReloadTypes();

    var embedding = new Vector(searchEmbedding.Vector.ToArray());

    var results = await con.QueryAsync<SearchResult>(
        """
        SELECT title, url, embedding <=> @embedding as distance
        FROM articles
        ORDER BY embedding <=> @embedding
        LIMIT @limit
        """,
        new { embedding, limit });

    return Results.Ok(new { query, results });
});

app.Run();

record SearchResult(string Title, string Url, double Distance);
