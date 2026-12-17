# Architecture Proposal: Multi-Tenant AI-Powered HR Knowledge Management System

**Date:** 2026-12-17
**Target Runtime:** .NET 10.0 (`HRKnowledgeBase` single ASP.NET Core Web API project)

## 1. High-Level Architecture

A clean, layered monolith inside one ASP.NET Core Web API project (`HRKnowledgeBase/`):
- **Controllers**: Thin HTTP layer handling DTO binding, model validation, and returning `ActionResult<T>` / `ProblemDetails`.
- **Middleware & Authorization**: Global exception-to-`ProblemDetails` middleware, rate limiting, CORS, JWT Bearer authentication, and claim-based `ITenantContext`.
- **Services**: Business logic (`AuthService`, `DocumentService`, `PdfIngestionJob`, `PdfTextExtractor`, `TextChunker`, `EmbeddingService`, `HybridRetriever`, `RagChatService`, `OpenRouterClient`, `EvaluationService`).
- **Data & Storage**: Single SQLite database (`hrkb.db`) accessed via EF Core (`ApplicationDbContext`) for relational entities + `Microsoft.Data.Sqlite` for FTS5 virtual table queries and vector BLOB linear scan; local disk storage (`Storage/Uploads/{CompanyId}/{Guid}.pdf`) for uploaded PDFs.
- **Background Processing**: Hangfire (`Hangfire.AspNetCore` + `Hangfire.Storage.SQLite`) executing `PdfIngestionJob` asynchronously.

## 2. Database Design (Single SQLite Database)

Relational tables managed by EF Core Migrations:
- `Companies` (`Id` GUID PK, `Name`, `Slug`, `CreatedAtUtc`, `IsActive`)
- `Users` (`Id` GUID PK, `CompanyId` FK, `Email` unique per company or globally, `PasswordHash`, `FullName`, `Role` [`CompanyAdmin`|`Employee`], `IsActive`, `CreatedAtUtc`)
- `RefreshTokens` (`Id` GUID PK, `UserId` FK, `TokenHash`, `ExpiresAtUtc`, `RevokedAtUtc`, `CreatedAtUtc`)
- `Documents` (`Id` GUID PK, `CompanyId` FK, `UploadedByUserId` FK, `OriginalFileName`, `StoredFileName`, `StoragePath`, `ContentHashSha256`, `FileSizeBytes`, `PageCount`, `Status` [`Uploaded`|`Processing`|`Processed`|`Failed`|`Rejected`], `StatusMessage`, `WarningsJson`, `CreatedAtUtc`, `ProcessedAtUtc`)
- `DocumentChunks` (`Id` GUID PK, `DocumentId` FK, `CompanyId` FK, `ChunkIndex`, `PageNumberStart`, `PageNumberEnd`, `Content`, `Embedding` BLOB, `EmbeddingDimension`, `CreatedAtUtc`)
- `Conversations` (`Id` GUID PK, `CompanyId` FK, `UserId` FK, `Title`, `IsArchived`, `CreatedAtUtc`, `UpdatedAtUtc`)
- `Messages` (`Id` GUID PK, `ConversationId` FK, `CompanyId` FK, `Role` [`User`|`Assistant`], `Content`, `CreatedAtUtc`)
- `MessageCitations` (`Id` GUID PK, `MessageId` FK, `DocumentId` FK, `DocumentName`, `PageNumberStart`, `PageNumberEnd`, `Excerpt`, `Score`)

Full-Text Search (created via migration SQL):
- `DocumentChunksFts` (`CREATE VIRTUAL TABLE DocumentChunksFts USING fts5(ChunkId UNINDEXED, CompanyId UNINDEXED, Content);`) kept in sync when chunks are inserted or deleted.

## 3. Multi-Tenancy & Security

- `ICurrentTenantService` reads `CompanyId`, `UserId`, and `Role` exclusively from `HttpContext.User` JWT claims.
- Every company-scoped query (`Documents`, `DocumentChunks`, `DocumentChunksFts`, `Conversations`, `Messages`) filters by `CompanyId == currentTenant.CompanyId` (and `UserId == currentTenant.UserId` for employee conversations).
- Request DTOs never accept `CompanyId`; any route `{id}` lookup verifies ownership and returns `404` or `403` on mismatch (IDOR protection).
- PDF uploads validate `.pdf` extension, `application/pdf` MIME, `%PDF-` header bytes, 10 MB max size, 200 max pages, and SHA-256 hash uniqueness per company. Files are saved to a GUID filename outside `wwwroot`.

## 4. PDF Ingestion, Hybrid Search & RAG Pipeline

1. **Upload**: `POST /api/documents` validates & saves file, creates `Documents` row (`Uploaded`), enqueues Hangfire `PdfIngestionJob`, returns `202 Accepted`.
2. **Extraction & Chunking**: `PdfIngestionJob` marks `Processing`, extracts pages via `UglyToad.PdfPig` (`ContentOrderTextExtractor`), records warnings for empty/scanned pages in mixed PDFs, rejects fully scanned/encrypted/insufficient-text PDFs, and splits into paragraph/sentence-aware chunks (default 1000 chars, 200 overlap) with 1-based page numbers.
3. **Embeddings**: Calls Ollama `/api/embed` (`all-minilm:l6-v2`), validates non-empty finite vectors and consistent dimensions, and stores BLOBs in `DocumentChunks` + text in `DocumentChunksFts` inside a single SQLite transaction.
4. **Hybrid Retrieval**: Embeds user query via Ollama, runs company-scoped cosine similarity scan + company-scoped FTS5 BM25 query, filters by `MinSimilarityThreshold` (`0.30`), and fuses rankings via Reciprocal Rank Fusion (`score = 1/(60 + rank_vec) + 1/(60 + rank_fts)`), returning `TopK=5`.
5. **Grounded Generation**: If 0 chunks pass threshold, short-circuits with a deterministic "insufficient information" response. Otherwise sends system prompt (instructing strict context-only answering, treating retrieved chunks as untrusted data against prompt injection, and forbidding fabricated citations) to OpenRouter `/chat/completions`, then verifies returned citations against retrieved chunks before persisting to `Messages` and `MessageCitations`.

## 5. Risks & Limitations

- **Linear Vector Scan**: `O(N)` per company query in SQLite. Fast for thousands of chunks per company (typical HR policy corpus), but would require an ANN index (e.g., `sqlite-vec` or Qdrant) at >100k chunks per tenant.
- **SQLite Concurrency**: Single-writer lock; mitigated via WAL mode (`PRAGMA journal_mode=WAL;`) and keeping Hangfire + EF Core transactions short.
- **Free OpenRouter Model Availability**: `recursive/flint-v1.1:free` may be rate-limited or deprecated; mitigated by making `OpenRouter:Model` configurable in `appsettings.json` / environment variables.
