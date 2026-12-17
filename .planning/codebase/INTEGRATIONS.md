# External Integrations

**Analysis Date:** 2026-12-17

## APIs & External Services

**Embedding Generation:**
- Ollama Local Inference API - Generates dense vector embeddings for document chunks and user queries via `POST api/embed`
  - SDK/Client: `System.Net.Http.HttpClient` (`PostAsJsonAsync` / `ReadFromJsonAsync<EmbeddingResponse>`) in `Embedfing manager.cs`
  - Endpoint: `http://localhost:11434/api/embed` (default `BaseAddress` set in `EmbeddingManager` constructor)
  - Model: `all-minilm:l6-v2` (default parameter in `EmbeddingManager`)
  - Auth: None (unauthenticated local HTTP endpoint)

**LLM Completion / Generation:**
- None - `program.cs` executes retrieval (`RAGRetriever.RetrieveAsync`) and prints top-K chunks to stdout without calling a chat/completion API

## Data Storage

**Databases:**
- SQLite - Local embedded relational database storing document chunks, metadata, and embeddings
  - Connection: Hardcoded default file path `./data/rag.sqlite3` via `SqliteConnectionStringBuilder` in `Vectorestore.cs`
  - Client: `Microsoft.Data.Sqlite` (`SqliteConnection`, `SqliteCommand`, `SqliteTransaction`)
  - Schema: Single table `Documents` (`Id TEXT PRIMARY KEY NOT NULL`, `Content TEXT NOT NULL`, `Metadata TEXT NOT NULL`, `Embedding BLOB NOT NULL`)
  - Vector Search: No native vector extension (e.g., `sqlite-vec`) is used; `VectorStore.SearchAsync` reads all rows and computes cosine similarity in-memory in C#

**File Storage:**
- Local filesystem only:
  - Reads `*.pdf` files recursively from `./data/pdf` in `program.cs`
  - Creates `./data/` directory (if needed) and persists `rag.sqlite3` in `Vectorestore.cs`

**Caching:**
- None

## Authentication & Identity

**Auth Provider:**
- None - No user authentication, API keys, or authorization mechanisms exist

## Monitoring & Observability

**Error Tracking:**
- None - Exceptions (`ArgumentException`, `ArgumentNullException`, `HttpRequestException`, `InvalidOperationException`) propagate unhandled to the console

**Logs:**
- Standard output (`Console.WriteLine`) across `program.cs`, `Embedfing manager.cs`, `Vectorestore.cs`, and `RAGreteriver.cs`

## CI/CD & Deployment

**Hosting:**
- Local execution only (no cloud, container, or server hosting configuration)

**CI Pipeline:**
- None

## Environment Configuration

**Required env vars:**
- None - No environment variables are read; all endpoints, model names, and file paths use hardcoded defaults

**Secrets location:**
- Not applicable (no `.env*` files or secret stores present)

## Webhooks & Callbacks

**Incoming:**
- None

**Outgoing:**
- None

---

*Integration audit: 2026-12-17*
