# Multi-Tenant AI-Powered HR Knowledge Management System

> **Status:** Implemented & Verified (All 6 Phases Complete; `dotnet test` 5/5 passing)
> **Last Updated:** 2026-12-17

## Project Overview

A production-oriented, multi-tenant HR Knowledge Management System **backend API** built as a **single** ASP.NET Core Web API project (`HRKnowledgeBase`, .NET 10, C#). Companies upload HR policies, SOPs, and employment contracts as PDFs, and employees ask natural-language questions to receive AI-generated answers strictly grounded in their company's uploaded documents with verifiable citations (original PDF filename, 1-based page number, and extracted excerpt).

## How to Run

1. **Configure secrets** (never commit keys):
   ```powershell
   cd HRKnowledgeBase
   dotnet user-secrets init
   dotnet user-secrets set "Jwt:SigningKey" "YOUR_32_PLUS_CHAR_SECRET_KEY"
   dotnet user-secrets set "OpenRouter:ApiKey" "YOUR_OPENROUTER_API_KEY"
   ```
   *(Or set environment variables `Jwt__SigningKey` and `OpenRouter__ApiKey`.)*
2. **Ensure Ollama is running locally** with `all-minilm:l6-v2`:
   ```powershell
   ollama pull all-minilm:l6-v2
   ```
3. **Run backend tests & start the API**:
   ```powershell
   dotnet test
   dotnet run
   ```
   Swagger UI is available in Development at `/swagger` (`http://localhost:5105`).

4. **Start the Next.js frontend** (`hr-knowledge-frontend/`):
   ```powershell
   cd hr-knowledge-frontend
   npm run dev
   ```
   Open `http://localhost:3000`. The frontend stores the JWT access token in memory and uses the `HttpOnly` refresh cookie (`hrkb_refresh_token`) with `credentials: "include"`.

## Implemented Architecture

- **Single Project**: `HRKnowledgeBase/HRKnowledgeBase.csproj` (.NET 10.0)
- **Database**: Single SQLite database (`hrkb.db`, WAL mode) with EF Core entities + `DocumentChunksFts` (SQLite FTS5) + `BLOB` vector embeddings; Hangfire SQLite storage (`hrkb-hangfire.db`).
- **Auth & Multi-Tenancy**: `AuthController`, `CompaniesController`, `UsersController` with `PasswordHasher<User>`, JWT access tokens (30 min), DB-backed refresh tokens (7 days) with logout revocation, `CompanyAdmin`/`Employee` RBAC, and claim-derived `ICurrentTenantService`.
- **PDF Ingestion**: `DocumentsController`, `PdfFileValidator` (`.pdf`, `application/pdf`, `%PDF-`, 10 MB, SHA-256 deduplication), `LocalPdfStorageService` (GUID filenames, path-traversal guard), Hangfire `PdfIngestionJob`, `PdfTextExtractor` (OCR-free `PdfPig` handling scanned/empty/corrupted/encrypted/mixed PDFs), and `TextChunker`.
- **Embeddings & Hybrid Search**: `EmbeddingService` (Ollama `/api/embed` with batching & dimension validation), `SqliteVectorAndFtsStore` (company-scoped vector BLOB scan + FTS5 BM25), and `HybridRetriever` (RRF `k=60`, `TopK=5`, `MinSimilarityThreshold=0.30`).
- **Grounded RAG & Chat**: `OpenRouterClient`, `RagChatService` (no-answer short-circuit, prompt-injection defense, verified citations), and `ChatController`.
- **Security, Evaluation & Tests**: Global `ProblemDetails` exception middleware, fixed-window rate limiting, CORS, `EvaluationController` + `Evaluation/hr-eval-dataset.json`, and xUnit + `WebApplicationFactory` tests in `HRKnowledgeBase/Tests/`.

## Completed Roadmap

- [x] **Phase 1: Project Foundation, Database & Multi-Tenant Core**
- [x] **Phase 2: Authentication, RBAC & Company/User Management**
- [x] **Phase 3: PDF Upload, Validation & Hangfire Ingestion Pipeline**
- [x] **Phase 4: Embeddings, Hybrid Search & RAG Retrieval**
- [x] **Phase 5: OpenRouter LLM, Grounded RAG & Conversation History**
- [x] **Phase 6: Security Hardening, Evaluation Suite & Tests**

## Next Step

Run the API with `cd HRKnowledgeBase; dotnet run`, open `/swagger` in Development, and test the end-to-end flow (register company → upload PDF → ask HR question).
