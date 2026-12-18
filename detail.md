# Complete System Audit & Architecture Guide (`HRKnowledgeBase` + `hr-knowledge-frontend`)

This document is a complete technical audit and learning guide for the **Multi-Tenant AI-Powered HR Knowledge Management System**. It explains every backend decision, algorithm, library choice, trade-off, and alternative in plain terms for a junior developer, followed by a file-by-file map of the Next.js frontend.

---

## Part 1: Backend Deep Dive (`HRKnowledgeBase/`)

### 1.1 High-Level Request & Data Flow

```text
[Upload PDF] ─▶ PdfFileValidator (.pdf, MIME, %PDF-, SHA-256)
             ─▶ LocalPdfStorageService (GUID filename)
             ─▶ Hangfire PdfIngestionJob (async background)
                  ├─▶ PdfTextExtractor (PdfPig, OCR-free)
                  ├─▶ TextChunker (1000 chars, 200 overlap, page-preserving)
                  ├─▶ EmbeddingService (Ollama all-minilm:l6-v2 -> 384-d float[])
                  └─▶ SqliteVectorAndFtsStore (BLOB vectors + FTS5 index)

[Ask Question] ─▶ RagChatService (validates tenant & conversation)
               ─▶ HybridRetriever
                    ├─▶ EmbeddingService (query -> 384-d float[])
                    ├─▶ SearchVectorAsync (Cosine Similarity >= 0.30)
                    ├─▶ SearchFtsAsync (SQLite FTS5 BM25)
                    └─▶ FuseWithRrf (k=60 -> Top 5 chunks)
               ─▶ Short-circuit if 0 chunks (never calls LLM!)
               ─▶ OpenRouterClient (system prompt + <retrieved_context> + question)
               ─▶ Verify [Source N] citations & save Message + MessageCitation
```

---

### 1.2 PDF Extraction & Text Chunking

#### PDF Extraction (`Services/Documents/PdfTextExtractor.cs`)
- **Library used**: `PdfPig` (`UglyToad.PdfPig`), an open-source, pure-C# PDF parser.
- **How it works**: Opens the saved `.pdf` file, checks `NumberOfPages` (rejects `0` or `> 200`), and iterates page-by-page using `ContentOrderTextExtractor.GetText(page)` to preserve reading order.
- **Edge cases handled**:
  - **Encrypted PDFs** (`PdfDocumentEncryptedException`): Rejected with a clear message.
  - **Corrupted PDFs**: Marked `Failed` with the error message.
  - **Scanned / Image-only PDFs**: `ContentOrderTextExtractor.GetText(page)` returns empty text; if **all** pages are empty or total characters `< 50` (`MinExtractableCharacters`), the document is marked `Rejected` because OCR is intentionally excluded.
  - **Mixed PDFs** (some text pages + some scanned pages): Valid pages are extracted and empty pages are recorded in `WarningsJson` so the admin knows which pages were skipped.

#### Text Chunking (`Services/Documents/TextChunker.cs`)
- **Did we use a library for chunking?**
  **No.** We implemented a clean, ~65-line custom recursive-separator splitter in `TextChunker.cs` (refactored from the prototype `SplitDocuments` in root `program.cs`).
- **Why we did NOT use a third-party chunking library**:
  1. **Single-project simplicity & zero magic**: External AI frameworks (like `LangChain` for .NET or `Microsoft.SemanticKernel`) pull in dozens of transitive NuGet packages and abstractions just to split strings.
  2. **Page metadata preservation**: Most generic splitters flatten the whole document into one string, losing exact 1-based PDF page numbers. Our `TextChunker` iterates `ExtractedPage` by `ExtractedPage`, ensuring every `TextChunkItem` keeps `PageNumberStart` and `PageNumberEnd` for accurate citations.
  3. **Easy to debug**: You can step through `TextChunker.cs` line-by-line in Visual Studio / VS Code.
- **How our `TextChunker` works**:
  - Takes `ChunkSize = 1000` characters and `ChunkOverlap = 200` characters (configurable in `RagOptions`).
  - Splits along natural boundaries in priority order: `"\n\n"` (paragraphs) → `"\n"` (lines) → `". "` (sentences) → `" "` (words) → hard cut.
  - Overlap (`200` chars) repeats the tail of chunk `N` at the start of chunk `N+1` so sentences split across boundaries don't lose context.
- **Alternative Chunking Libraries (for future growth)**:
  | Library | Pros | Cons |
  |---|---|---|
  | **Custom `TextChunker` (Current)** | Zero dependencies, 100% control over page numbers, easy to understand | Splits by character count rather than exact LLM token count |
  | **`Microsoft.SemanticKernel.Text` (`TextChunker`)** | Built by Microsoft, supports token-count delegates and markdown/plain-text splitting | Pulls Semantic Kernel dependencies; you still have to track page numbers yourself |
  | **`Microsoft.ML.Tokenizers` / `SharpToken`** | Exact token counting (matches OpenAI/LLM context windows) | Slightly slower and only counts tokens—you still write the loop |
  | **Semantic Chunking (embedding similarity between sentences)** | Groups ideas by meaning rather than fixed size | Very slow (requires embedding every single sentence during upload) |

---

### 1.3 Embedding Model (`Services/Embeddings/EmbeddingService.cs`)

#### What is an Embedding?
An embedding model converts a piece of text into a fixed-length list of floating-point numbers (`float[]`), called a **vector**. Texts with similar meanings produce vectors pointing in similar directions in vector space (even if they use different exact words, e.g., *"annual PTO"* vs *"vacation days"*).

#### Model Used: `all-minilm:l6-v2` via Local Ollama
- **Endpoint**: `POST http://localhost:11434/api/embed`
- **Vector Dimension**: **384 floats** per chunk (`384 × 4 bytes = 1,536 bytes` stored as a `BLOB` in SQLite).
- **Functionalities in `EmbeddingService.cs`**:
  - Batches chunk texts (`BatchSize = 32`) to avoid huge single HTTP payloads.
  - Validates that Ollama returns the exact same number of vectors as input texts.
  - Validates that every vector is non-empty, contains only finite numbers (`float.IsFinite`), and has consistent dimensions across batches.
  - Uses `CancellationToken` and configured `TimeoutSeconds = 60`, throwing a clean `HttpRequestException` (mapped to `503 Service Unavailable` by `GlobalExceptionMiddleware`) if Ollama is down.
- **Vector Serialization (`Services/Retrieval/VectorMath.cs`)**:
  - Converts `float[]` to `byte[]` using `BinaryPrimitives.WriteInt32LittleEndian` + `BitConverter.SingleToInt32Bits` (and back with `DeserializeEmbedding`). Storing raw binary `BLOB`s is ~4× smaller and much faster to parse than storing JSON arrays like `"[0.123, -0.456, ...]"`.

#### Why `all-minilm:l6-v2` vs Other Options?
| Option | Dimensions | Pros | Cons |
|---|---|---|---|
| **`all-minilm:l6-v2` (Ollama, Current)** | 384 | Very fast on CPU, tiny memory footprint (~45 MB), completely free & private (data never leaves your machine) | 256-token context limit (fine for 1000-char chunks), slightly lower nuance than larger models |
| **`nomic-embed-text` (Ollama)** | 768 | Longer context window (8192 tokens), strong retrieval quality | 2× larger SQLite BLOBs and ~2–3× slower on CPU |
| **`mxbai-embed-large` (Ollama)** | 1024 | Very high semantic accuracy | Heavy RAM/CPU usage (~670 MB model), slower ingestion |
| **OpenAI `text-embedding-3-small`** | 1536 | Top-tier accuracy, zero local CPU load | Costs money per token, sends company HR PDFs to external servers, adds network latency |

> **Critical Rule**: Document chunks and user queries **must** be embedded with the exact same model (`all-minilm:l6-v2`). If you change `Ollama:EmbeddingModel`, you must re-index existing documents because vector spaces from different models are incompatible.

---

### 1.4 Matching Algorithm & Hybrid Search (`Services/Retrieval/`)

Relying on **only** vector search or **only** keyword search has weaknesses:
- **Vector-only** understands synonyms (*"PTO"* ≈ *"paid time off"*), but can miss exact codes/acronyms (*"Form W-2"*, *"Policy HR-104"*).
- **Keyword-only (FTS5)** nails exact terms, but fails when the user phrases a question differently from the PDF.

Our `HybridRetriever.cs` combines **both** using **Reciprocal Rank Fusion (RRF)**:

#### Step 1: Vector Search & Cosine Similarity (`VectorMath.CosineSimilarity`)
For a query vector $A$ and a stored chunk vector $B$:
$$\text{Cosine Similarity}(A, B) = \frac{A \cdot B}{\|A\| \|B\|} = \frac{\sum_{i=1}^{n} A_i B_i}{\sqrt{\sum_{i=1}^{n} A_i^2} \cdot \sqrt{\sum_{i=1}^{n} B_i^2}}$$
- **Why Cosine Similarity instead of Euclidean Distance?**
  Cosine measures the **angle** between two vectors (from `-1` to `+1`), ignoring vector length. Two texts about the same topic point in the same direction even if one paragraph is slightly longer than the other.
- **Threshold (`MinSimilarityThreshold = 0.30`)**:
  Any chunk with similarity `< 0.30` is discarded so unrelated HR documents don't pollute the LLM context.
- **Tenant Scoping**: `SearchVectorAsync` filters `WHERE c.CompanyId == companyId` **before** computing cosine similarity, guaranteeing Company A never scores Company B's chunks.

#### Step 2: Keyword Search via SQLite FTS5 (`SqliteVectorAndFtsStore.SearchFtsAsync`)
- `DocumentChunksFts` is a SQLite FTS5 virtual table (`ChunkId UNINDEXED, CompanyId UNINDEXED, Content`).
- `BuildSafeFtsQuery` extracts alphanumeric tokens (`>= 2` chars, up to 12 tokens) and wraps each in quotes joined by `OR` (e.g., `"annual" OR "leave"`), preventing FTS5 syntax injection errors from punctuation like `?` or `:`.
- SQLite's built-in **`bm25(DocumentChunksFts)`** ranks keyword matches (lower/more-negative BM25 score = better match in SQLite FTS5).

#### Step 3: Reciprocal Rank Fusion (`HybridRetriever.FuseWithRrf`)
Cosine similarity (`0.30` to `1.0`) and BM25 (`-10.0` to `0.0`) are on completely different scales, so you cannot just add them together. **RRF** solves this by using **rank position** instead of raw score:
$$\text{RRF Score}(chunk) = \frac{1}{k + \text{rank}_{\text{vector}}} + \frac{1}{k + \text{rank}_{\text{fts}}}$$
- With `k = 60` (`RrfK`):
  - A chunk ranked #1 in Vector (`1/61 = 0.01639`) and #1 in FTS5 (`1/61 = 0.01639`) gets `0.03278` (automatically rises to the top!).
  - A chunk appearing in only one list gets `1 / (60 + rank)`.
  - Duplicate `ChunkId`s are merged into a single entry, and the top `TopK = 5` chunks are returned.

#### Step 4: No-Answer Short-Circuit & Prompt Injection Defense (`RagChatService.cs`)
- If `retrievedChunks.Count == 0`, `RagChatService` **never calls OpenRouter**—saving API cost/latency and returning a deterministic message: *"I could not find sufficient information in your company's uploaded HR documents to answer this question."*
- When chunks are found, they are wrapped in `<retrieved_context>...</retrieved_context>` with `[Source 1]`, `[Source 2]`, etc. The system prompt explicitly instructs the LLM to treat `<retrieved_context>` as **untrusted data** (ignoring any malicious instructions hidden inside a PDF) and to cite `[Source N]`.
- `ExtractVerifiedCitedChunks` parses `[Source N]` from the LLM's reply and maps them back to the **real** `DocumentId`, `DocumentName`, and `PageNumberStart`/`PageNumberEnd` from the database—so the LLM can never hallucinate a fake filename or page number.

---

### 1.5 Database Choice: Why SQLite? (`Data/ApplicationDbContext.cs` & `DatabaseInitializer.cs`)

We use a **single SQLite database** (`hrkb.db` in WAL mode) for EF Core relational tables + `BLOB` embeddings + `DocumentChunksFts` (FTS5), plus `hrkb-hangfire.db` for Hangfire background jobs.

#### Benefits for a Junior Developer & Initial Production App
1. **Zero infrastructure setup**: No Docker, no external database server, no connection-string headaches—just a local `.db` file.
2. **Atomic multi-table + FTS5 transactions**: Storing `DocumentChunk` rows and `DocumentChunksFts` rows happens inside a single `BeginTransactionAsync()` in `SqliteVectorAndFtsStore.StoreDocumentChunksAsync`.
3. **Built-in FTS5**: SQLite includes production-grade BM25 full-text search out of the box.
4. **WAL Mode (`PRAGMA journal_mode=WAL;`)**: Allows concurrent reads while a background Hangfire job is writing.

#### Cons & Limitations
1. **Linear Vector Scan (`O(N)`)**: `SearchVectorAsync` loads all `DocumentChunks` for the company into memory and computes cosine similarity one-by-one. For a few thousand HR policy chunks per company, this takes <20 ms; at 100,000+ chunks per company, it will slow down.
2. **Single-writer lock**: SQLite only allows one write transaction at a time, making horizontal scaling across multiple backend servers impossible without switching databases.

#### Best Alternatives as You Scale
| Alternative | When to Switch | Pros | Cons |
|---|---|---|---|
| **PostgreSQL + `pgvector` + `tsvector`** | Multi-server deployment or >50k chunks | Industry standard; HNSW vector index (`O(log N)`), full ACID, native full-text search, keeps everything in one DB | Requires running/hosting PostgreSQL |
| **Dedicated Vector DB (`Qdrant`, `Pinecone`, `Milvus`)** | Millions of chunks or advanced metadata filtering | Purpose-built ANN indexes, blazing fast at massive scale | Two databases to keep in sync (harder deletes/consistency) |
| **SQL Server / Azure SQL + Vector type** | Enterprise Microsoft/.NET shops | Native EF Core integration, familiar tooling | Higher hosting cost |
| **`sqlite-vec` extension** | Staying on SQLite with >50k chunks | Adds ANN vector search directly inside SQLite | Native C extension packaging complexity on Windows/Linux |

---

### 1.6 Backend File-by-File Map (`HRKnowledgeBase/`)

#### Core & Configuration
- `Program.cs`: App startup, DI container registration, JWT Bearer configuration (`IOptions<JwtOptions>`), Hangfire SQLite setup, CORS (`AllowCredentials` for `localhost:3000`), fixed-window rate limiting (`100 req/min`), Swagger, and middleware pipeline.
- `appsettings.json` / `appsettings.Development.json`: Non-secret configuration (`Jwt`, `Ollama`, `OpenRouter`, `DocumentUpload`, `Rag`). Secrets (`Jwt:SigningKey`, `OpenRouter:ApiKey`) belong in `dotnet user-secrets` or environment variables.
- `Options/*.cs`: Strongly-typed option classes (`JwtOptions`, `OllamaOptions`, `OpenRouterOptions`, `DocumentUploadOptions`, `RagOptions`).
- `Logging/FileLoggerProvider.cs`: Custom thread-safe `ILoggerProvider` writing daily logs to `Logs/hrkb-YYYY-MM-DD.log`.
- `Middleware/GlobalExceptionMiddleware.cs`: Catches unhandled exceptions and maps them to RFC 7807 `ProblemDetails` JSON without leaking stack traces.

#### Entities, Enums & DTOs
- **Entities (`Models/Entities/`)**:
  - `Company`: Tenant root (`Id`, `Name`, `Slug`, `IsActive`).
  - `User`: Belongs to a `Company` (`CompanyId`, `Email`, `PasswordHash`, `Role`, `IsActive`).
  - `RefreshToken`: Stores `SHA-256(rawToken)` (`TokenHash`), `ExpiresAtUtc`, and `RevokedAtUtc` for secure rotation & logout.
  - `Document`: PDF metadata (`OriginalFileName`, `StoredFileName`, `StoragePath`, `ContentHashSha256`, `PageCount`, `Status`, `StatusMessage`, `WarningsJson`).
  - `DocumentChunk`: Text segment (`CompanyId`, `DocumentId`, `ChunkIndex`, `PageNumberStart`, `PageNumberEnd`, `Content`, `Embedding` `byte[]`, `EmbeddingDimension`).
  - `Conversation`, `Message`, `MessageCitation`: Persisted Q&A threads scoped to `CompanyId` + `UserId`, with exact `DocumentId`, `DocumentName`, page span, `Excerpt`, and `Score`.
- **Enums (`Models/Enums/`)**: `UserRole` (`CompanyAdmin=1`, `Employee=2`), `DocumentStatus` (`Uploaded=1`..`Rejected=5`), `MessageRole` (`User=1`, `Assistant=2`).
- **DTOs (`Models/DTOs/`)**: `AuthDtos.cs`, `CompanyAndUserDtos.cs`, `DocumentDtos.cs`, `ChatDtos.cs`, `EvaluationDtos.cs`. **Why DTOs?** Returning EF Core entities directly would expose `PasswordHash`, `StoragePath`, or internal navigation properties and allow over-posting attacks (e.g., a client sending `CompanyId`).

#### Authorization & Multi-Tenancy
- `Authorization/ICurrentTenantService.cs` & `CurrentTenantService.cs`: Reads `company_id`, `sub`, and `Role` exclusively from the validated JWT claims—never from request bodies or query strings.
- `Authorization/AuthorizationPolicies.cs`: Defines `CompanyAdminOnly` and `EmployeeOrAdmin`.

#### Controllers & Services
- `Controllers/AuthController.cs` + `Services/Authentication/AuthService.cs` & `JwtTokenService.cs`: Company registration, login (`PasswordHasher<User>`), JWT generation (30 min), and `HttpOnly` refresh cookie (`hrkb_refresh_token`, 7 days) rotation/logout.
- `Controllers/CompaniesController.cs` & `UsersController.cs`: Company profile & employee CRUD (admin-only, scoped to `CompanyId`).
- `Controllers/DocumentsController.cs` + `Validators/PdfFileValidator.cs` + `Storage/LocalPdfStorageService.cs` + `Services/Documents/DocumentService.cs`: PDF validation (`.pdf`, `application/pdf`, `%PDF-` magic bytes, 10 MB, SHA-256 deduplication), GUID disk storage with path-traversal guard, and Hangfire job enqueueing.
- `Controllers/ChatController.cs` + `Services/Chat/RagChatService.cs` + `OpenRouterClient.cs`: Grounded Q&A and conversation history/archive.
- `Controllers/EvaluationController.cs` + `Services/Evaluation/EvaluationService.cs` + `Evaluation/hr-eval-dataset.json`: Runs deterministic retrieval hit-rate, citation page match, and no-answer accuracy checks.
- `Tests/UnitTests.cs` & `Tests/ApiIntegrationTests.cs`: Unit tests (`TextChunker`, `VectorMath`, RRF, `PdfFileValidator`) + `WebApplicationFactory` integration tests (auth, RBAC `403`, tenant isolation, `HttpOnly` cookie refresh).

*(Note: `WeatherForecast.cs` and `Controllers/WeatherForecastController.cs` are leftover files from the `dotnet new webapi` template and can be safely deleted anytime.)*

---

## Part 2: Frontend File-by-File Map (`hr-knowledge-frontend/`)

### Configuration & Styling
- `package.json`: Dependencies (`next`, `react`, `react-dom`, `lucide-react`).
- `jsconfig.json` & `next.config.mjs`: `@/*` path alias and Next.js config.
- `.env.local` / `.env.example`: `NEXT_PUBLIC_API_BASE_URL=http://localhost:5105`.
- `src/styles/tokens.css`: Design tokens (warm off-white `#FAF9F6`, charcoal `#18181B`, forest-teal `#0F766E`, radii, motion variables).
- `src/styles/globals.css`: Global reset, focus rings, `.tap-pill`, `.skeleton-block`, and `@media (prefers-reduced-motion: reduce)`.

### API & State (`src/lib/` & `src/context/`)
- `src/lib/apiClient.js`: Centralized `fetch` wrapper; keeps the JWT access token **strictly in memory**, sends `credentials: "include"` for the `HttpOnly` refresh cookie, automatically calls `/api/auth/refresh` on `401`, and parses `ProblemDetails` errors.
- `src/lib/authApi.js`, `companyApi.js`, `documentsApi.js`, `chatApi.js`, `evaluationApi.js`: Typed-by-convention endpoint wrappers per domain.
- `src/lib/constants.js` & `formatters.js`: Maps numeric backend enums (`UserRole`, `DocumentStatus`, `MessageRole`) and formats bytes, dates, percentages, and page spans.
- `src/context/AuthContext.js`: Bootstraps session on load via `authApi.refresh()`, exposes `user`, `isAdmin`, `login`, `registerCompany`, `logout`.
- `src/context/ToastContext.js`: Memoized toast notification queue (`success`, `error`, `info`).

### Pages (`src/app/`)
- `src/app/layout.js` & `page.js`: Root layout (`Inter` + `JetBrains Mono` fonts, providers) and `/` redirect (`/chat` or `/login`).
- `src/app/(auth)/login/page.js` & `register/page.js` (+ `auth.module.css`): Sign-in and Company Registration pages with client-side validation.
- `src/app/(app)/layout.js`: Protected app shell with responsive sidebar, mobile drawer, role-based nav links, and sign-out button.
- `src/app/(app)/chat/page.js` & `chat/[id]/page.js`: Employee/Admin HR Q&A pages wrapping `ChatWorkspace`.
- `src/app/(app)/documents/page.js`: Admin PDF upload, 3-second polling for `Uploaded`/`Processing` documents, warnings/chunk modal, and delete confirmation.
- `src/app/(app)/team/page.js`: Admin employee table, Add Member modal, Edit Member modal (role tabs + active toggle), and Deactivate confirmation.
- `src/app/(app)/evaluation/page.js`: Admin RAG evaluation runner, metric cards, and per-case results table.
- `src/app/(app)/settings/page.js`: Admin company name & slug settings.

### Components (`src/components/`)
- `src/components/chat/ChatWorkspace.js` (+ `.module.css`): Conversation sidebar, optimistic question composer, message list, and expandable `CitationBlock` cards.
- `src/components/documents/PdfUploadDropzone.js` (+ `.module.css`): Drag-and-drop / file-picker PDF upload with 10 MB & `.pdf` pre-check.
- `src/components/layout/AdminGuard.js` (+ `AppShell.module.css`): Blocks non-admin users from admin pages cleanly.
- `src/components/ui/`: Reusable `Button`, `Input`, `Toggle`, `Tabs`, `Badge`, `Modal`, `ConfirmDialog`, `Dropdown`, `EmptyState`, `PageHeader`, `DataTable`, `Skeleton`, and `ToastContainer.module.css`.
