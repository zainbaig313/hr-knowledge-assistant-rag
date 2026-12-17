<!-- refreshed: 2026-12-17 -->
# Architecture

**Analysis Date:** 2026-12-17

## System Overview

```text
┌─────────────────────────────────────────────────────────────┐
│                CLI Entry Point & Ingestion                   │
│                        `program.cs`                          │
│   PDF Discovery ─► Text Extraction ─► Chunking ─► Console    │
└────────┬──────────────────┬──────────────────┬──────────────┘
         │                  │                  │
         ▼                  ▼                  ▼
┌─────────────────┐  ┌────────────────────────────────────────┐
│ Embedding Layer │  │           Retrieval Layer              │
│ `Embedfing      │◄─┤         `RAGreteriver.cs`              │
│  manager.cs`    │  │   (`RAGRetriever`, `RetrievedDocument`)│
└────────┬────────┘  └─────────────────┬──────────────────────┘
         │                             │
         │ HTTP POST /api/embed        │ Vector Search
         ▼                             ▼
┌─────────────────┐  ┌────────────────────────────────────────┐
│  Local Ollama   │  │         Persistence & Vector           │
│  Inference API  │  │            `Vectorestore.cs`           │
│ localhost:11434 │  │   (`VectorStore` + SQLite BLOB store)  │
└─────────────────┘  └────────────────────────────────────────┘
```

## Component Responsibilities

| Component | Responsibility | File |
|-----------|----------------|------|
| Entry Point & Ingestion | Scans `./data/pdf`, extracts per-page PDF text/metadata, splits text into chunks, orchestrates indexing and sample query execution | `program.cs` |
| Embedding Client | Calls local Ollama `api/embed` endpoint via `HttpClient` to convert text batches into `float[][]` vectors | `Embedfing manager.cs` |
| Vector Store | Manages SQLite `Documents` table, serializes/deserializes `float[]` embeddings as little-endian BLOBs, and executes brute-force cosine similarity search | `Vectorestore.cs` |
| RAG Retriever | Coordinates query embedding via `EmbeddingManager` and top-K similarity lookup via `VectorStore`; defines `RetrievedDocument` | `RAGreteriver.cs` |

## Pattern Overview

**Overall:** Monolithic, script-driven pipeline with lightweight service classes in the global namespace.

**Key Characteristics:**
- Top-level C# program (`program.cs`) sequentially executes ingestion, indexing, and a single hardcoded query in one run.
- Manual dependency wiring via constructor injection (`EmbeddingManager` takes `HttpClient`; `RAGRetriever` takes `VectorStore` and `EmbeddingManager`) without a DI container.
- All classes reside in the global namespace with no interfaces, abstractions, or project/solution manifest files (`.csproj`/`.sln`) currently present in the repository.
- Synchronous-looking pipeline backed by `async`/`await` I/O calls for HTTP embedding requests and SQLite operations.

## Layers

**Entry Point & Document Processing Layer:**
- Purpose: Discovers PDFs, extracts text and document metadata per page, and splits pages into overlapping character chunks.
- Location: `program.cs`
- Contains: Top-level orchestration script and `SplitDocuments` local static helper (`program.cs:92-164`).
- Depends on: `UglyToad.PdfPig`, `LangChain.DocumentLoaders.Document`, `EmbeddingManager`, `VectorStore`, `RAGRetriever`.
- Used by: End-user CLI execution.

**Embedding Layer:**
- Purpose: Abstracts HTTP communication with the local Ollama embedding API.
- Location: `Embedfing manager.cs`
- Contains: `EmbeddingManager` and private `EmbeddingResponse` DTO (`Embedfing manager.cs:75-79`).
- Depends on: `System.Net.Http.HttpClient`, `System.Net.Http.Json`, Ollama server at `http://localhost:11434/`.
- Used by: `program.cs` (batch chunk embedding) and `RAGRetriever` (single query embedding).

**Retrieval Layer:**
- Purpose: Bridges natural-language queries and vector similarity search.
- Location: `RAGreteriver.cs`
- Contains: `RAGRetriever` and `RetrievedDocument` result model.
- Depends on: `EmbeddingManager` and `VectorStore`.
- Used by: `program.cs`.

**Persistence & Vector Search Layer:**
- Purpose: Stores document content, JSON-serialized metadata, and binary-packed embeddings in SQLite; performs in-memory cosine similarity ranking over all stored rows.
- Location: `Vectorestore.cs`
- Contains: `VectorStore` with async factory `CreateAsync`, `AddDocumentsAsync`, `GetCountAsync`, `SearchAsync`, and binary/math helpers (`SerializeEmbedding`, `DeserializeEmbedding`, `CosineSimilarity`).
- Depends on: `Microsoft.Data.Sqlite`, `System.Text.Json`, `System.Buffers.Binary`, `LangChain.DocumentLoaders.Document`, `RetrievedDocument`.
- Used by: `program.cs` and `RAGRetriever`.

## Data Flow

### Ingestion & Indexing Path

1. Recursively enumerate `*.pdf` files under `./data/pdf` (`program.cs:15-19`).
2. Open each PDF with `PdfDocument.Open`, extract file-level metadata, and extract per-page text via `ContentOrderTextExtractor.GetText(page)` into `LangChain.DocumentLoaders.Document` instances (`program.cs:25-70`).
3. Split page `Document` objects into overlapping chunks (`chunkSize = 1000`, `chunkOverlap = 200`) using `SplitDocuments`, cloning page metadata onto each chunk (`program.cs:92-164`, `program.cs:172`).
4. Extract `PageContent` strings and post them in a single batch to Ollama `api/embed` (`all-minilm:l6-v2`) via `EmbeddingManager.GenerateEmbeddingsAsync` (`program.cs:176-187`, `Embedfing manager.cs:27-73`).
5. Initialize `./data/rag.sqlite3` (`CREATE TABLE IF NOT EXISTS Documents`) via `VectorStore.CreateAsync()` and insert all chunks and little-endian `float[]` BLOBs inside a single SQLite transaction via `VectorStore.AddDocumentsAsync` (`program.cs:190-192`, `Vectorestore.cs:18-124`).

### Query & Retrieval Path

1. Invoke `RAGRetriever.RetrieveAsync(query, topK: 5)` from `program.cs:203-206`.
2. Embed the query string by calling `_embeddingManager.GenerateEmbeddingsAsync(new List<string> { query })` (`RAGreteriver.cs:48-51`).
3. Execute `VectorStore.SearchAsync(queryEmbedding, topK, scoreThreshold)` (`RAGreteriver.cs:53-56`), which reads all rows from `Documents`, deserializes every `Embedding` BLOB, computes `CosineSimilarity`, filters by `scoreThreshold` (default `-2.0f`), sorts descending, takes `topK`, and assigns 1-based `Rank` (`Vectorestore.cs:139-205`).
4. Print ranked `RetrievedDocument` results (`Id`, `Content`, `Distance`, `SimilarityScore`, `Metadata`) to `Console` (`program.cs:209-225`).

**State Management:**
- Stateless across executions except for persistent SQLite storage at `./data/rag.sqlite3` (`Vectorestore.cs:19`).
- `EmbeddingManager.EmbeddingDimension` caches the vector length from the most recent `GenerateEmbeddingsAsync` call in instance state (`Embedfing manager.cs:14`, `Embedfing manager.cs:66`).

## Key Abstractions

**`Document` (`LangChain.DocumentLoaders.Document`):**
- Purpose: Standard carrier for text content (`PageContent`) and arbitrary key-value metadata (`Metadata`) between PDF loading, chunking, and SQLite persistence.
- Examples: `program.cs:62`, `program.cs:150`, `Vectorestore.cs:53`.
- Pattern: External DTO reused across ingestion and storage boundaries.

**`RetrievedDocument`:**
- Purpose: Represents a ranked search hit returned by `VectorStore.SearchAsync` and `RAGRetriever.RetrieveAsync`.
- Examples: `RAGreteriver.cs:6-19`, `Vectorestore.cs:185-193`.
- Pattern: Plain POCO with `Id`, `Content`, `Metadata`, `SimilarityScore`, `Distance`, and `Rank`.

**Async Factory Pattern (`VectorStore.CreateAsync`):**
- Purpose: Ensures the target directory and SQLite `Documents` table exist before returning a usable `VectorStore` instance.
- Examples: `Vectorestore.cs:10-50`.
- Pattern: Private constructor paired with `public static async Task<VectorStore> CreateAsync(...)`.

## Entry Points

**CLI / Top-Level Script:**
- Location: `program.cs`
- Triggers: Direct execution of the compiled .NET console application.
- Responsibilities: Runs full PDF ingestion, embedding generation, SQLite insertion, and a single sample retrieval query (`"What is ASP.NET Core?"`) sequentially on every run.

## Architectural Constraints

- **Database connection lifecycle:** Every `VectorStore` method opens and disposes a new `SqliteConnection` per call (`Vectorestore.cs:29`, `Vectorestore.cs:73`, `Vectorestore.cs:128`, `Vectorestore.cs:158`).
- **Full-table-scan vector search:** `VectorStore.SearchAsync` loads and deserializes every row in `Documents` into memory to compute cosine similarity (`Vectorestore.cs:163-194`); no approximate nearest neighbor (ANN) index or `sqlite-vec` extension is used.
- **Hardcoded local inference dependency:** `EmbeddingManager` defaults to `http://localhost:11434/` and model `all-minilm:l6-v2` (`Embedfing manager.cs:18-24`).
- **Global namespace & missing project file:** All types are declared in the global namespace without a `.csproj` or `.sln` file in the repository root.

## Anti-Patterns

### Unconditional Re-Ingestion on Startup

**What happens:** Every execution of `program.cs` scans `./data/pdf`, re-embeds every chunk, and inserts duplicate rows with new `doc_{Guid.NewGuid():N}_{i}` IDs into `./data/rag.sqlite3` (`program.cs:15-192`, `Vectorestore.cs:111`).
**Why it's wrong:** Repeated runs duplicate every document chunk in SQLite, inflating storage and causing `SearchAsync` to return duplicate results.
**Do this instead:** Separate ingestion from querying (e.g., via CLI subcommands) or deduplicate/upsert by deterministic document/chunk IDs in `Vectorestore.cs`.

### Single-Batch Embedding Without Chunking

**What happens:** `program.cs:186-187` passes the entire `texts` list in one HTTP POST to Ollama `api/embed` (`Embedfing manager.cs:40-49`).
**Why it's wrong:** Large PDF corpora can exceed Ollama request size or HTTP timeout limits in a single payload.
**Do this instead:** Batch `texts` into fixed-size slices inside `EmbeddingManager.GenerateEmbeddingsAsync` (`Embedfing manager.cs:27`) before posting to `api/embed`.

## Error Handling

**Strategy:** Fail-fast argument validation and explicit exception throwing; no try/catch recovery or retry loops.

**Patterns:**
- Guard clauses throw `ArgumentNullException`, `ArgumentException`, `InvalidOperationException`, or `HttpRequestException` (`Embedfing manager.cs:33-64`, `Vectorestore.cs:56-109`, `Vectorestore.cs:144-177`, `RAGreteriver.cs:39-43`).
- Unhandled exceptions propagate directly to the top-level `program.cs` process exit.

## Cross-Cutting Concerns

**Logging:** `Console.WriteLine` diagnostic statements across `program.cs`, `Embedfing manager.cs`, `Vectorestore.cs`, and `RAGreteriver.cs`.
**Validation:** Input null/empty/whitespace, dimension consistency, and `float.IsFinite` checks at method boundaries in `Embedfing manager.cs`, `Vectorestore.cs`, and `RAGreteriver.cs`.
**Authentication:** Not applicable (local filesystem, local SQLite file, unauthenticated local Ollama HTTP endpoint).

---

*Architecture analysis: 2026-12-17*
