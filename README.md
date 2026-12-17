# Multi-Tenant AI-Powered HR Knowledge Management System

> **Status:** Approved & Initialized (Ready for Phase 1)
> **Last Updated:** 2026-12-17

## Project Overview

A production-oriented, multi-tenant HR Knowledge Management System **backend API** built as a **single** ASP.NET Core Web API project (`HRKnowledgeBase`, .NET 10, C#). Companies upload HR policies, SOPs, and employment contracts as PDFs, and employees ask natural-language questions to receive AI-generated answers strictly grounded in their company's uploaded documents with verifiable citations (original PDF filename, 1-based page number, and extracted excerpt).

## Mandatory Constraints

- **Single .NET Project**: `dotnet new webapi -o HRKnowledgeBase` (no separate class library projects).
- **Backend Only**: No frontend UI in v1.
- **No OCR**: PDF text extraction only via `UglyToad.PdfPig`; scanned/unreadable PDFs are rejected or flagged.
- **PDF Only**: Only `.pdf` uploads are supported.
- **Strict Multi-Tenancy**: `CompanyId` is derived exclusively from authenticated JWT claims—never trusted from client input.
- **No Hardcoded Secrets**: API keys, passwords, and JWT secrets live in configuration/environment variables.

## Approved Architecture & Key Decisions

| Area | Decision |
|------|----------|
| **Runtime & Framework** | .NET 10.0 (`10.0.402` installed), ASP.NET Core Web API |
| **Database** | Single SQLite database (`hrkb.db`, WAL mode) combining EF Core relational entities, SQLite FTS5 (`DocumentChunksFts`), and `BLOB` vector embeddings |
| **Authentication** | Self-service company registration (`Company` + initial `CompanyAdmin`), `PasswordHasher<User>`, JWT access tokens (15–30 min) + DB-backed refresh tokens (7 days) with logout revocation |
| **Authorization** | Role-based (`CompanyAdmin`, `Employee`) via ASP.NET Core policies; `CompanyAdmin` creates employees directly with a temporary password |
| **PDF Upload & Limits** | Max 10 MB, max 200 pages, `.pdf` + `application/pdf` + `%PDF-` signature validation, GUID storage filename, SHA-256 duplicate rejection per company |
| **Background Processing** | Hangfire (`Hangfire.AspNetCore` + SQLite storage) transitioning documents `Uploaded` → `Processing` → `Processed` / `Failed` / `Rejected` |
| **Embeddings** | Local Ollama (`http://localhost:11434/api/embed`, `all-minilm:l6-v2` configurable) |
| **Hybrid Search** | Company-scoped Cosine Similarity + SQLite FTS5 BM25 fused with Reciprocal Rank Fusion (`k=60`, `TopK=5`, `MinSimilarityThreshold=0.30`) |
| **LLM & Grounding** | OpenRouter (`https://openrouter.ai/api/v1`, `recursive/flint-v1.1:free` configurable), no-answer short-circuit when no chunks pass threshold, prompt-injection defense, verified citations |
| **Conversations** | Indefinite retention isolated by `CompanyId` + `UserId`, with employee delete/archive support |
| **Evaluation** | `CompanyAdmin` evaluation endpoint + curated JSON dataset (deterministic hit-rate, citation match, no-answer checks + optional LLM-as-judge) |

## What Has Happened So Far

1. **Codebase Mapping (`/gsd-map-codebase`)**: Inspected existing root prototype files (`program.cs`, `Embedfing manager.cs`, `Vectorestore.cs`, `RAGreteriver.cs`) and generated `.planning/codebase/` (7 analysis documents, committed at `f064261`).
2. **Requirements & Architecture (`/gsd-new-project`)**: Gathered all architectural decisions, designed the 6-phase plan, and committed GSD planning docs (`.planning/PROJECT.md`, `.planning/REQUIREMENTS.md`, `.planning/ROADMAP.md`, `.planning/ARCHITECTURE.md`, `.planning/STATE.md`, `.planning/config.json` at `b7ac8d7`).
3. **Approval Gate**: User approved the requirements, architecture, and roadmap.

## Development Roadmap

- [ ] **Phase 1: Project Foundation, Database & Multi-Tenant Core** — Create `HRKnowledgeBase` Web API, folder structure, Options pattern, `ProblemDetails` middleware, Swagger, EF Core + SQLite FTS5 schema, and `ICurrentTenantService`.
- [ ] **Phase 2: Authentication, RBAC & Company/User Management** — `AuthController`, `CompaniesController`, `UsersController`, JWT + refresh tokens, password hashing, RBAC, and tenant isolation.
- [ ] **Phase 3: PDF Upload, Validation & Hangfire Ingestion Pipeline** — `DocumentsController`, strict PDF validation, SHA-256 deduplication, Hangfire `PdfIngestionJob`, PdfPig OCR-free extraction, and page-preserving `TextChunker`.
- [ ] **Phase 4: Embeddings, Hybrid Search & RAG Retrieval** — Refactor `EmbeddingManager` and `VectorStore` into company-scoped `EmbeddingService`, `SqliteVectorAndFtsStore`, and RRF `HybridRetriever`.
- [ ] **Phase 5: OpenRouter LLM, Grounded RAG & Conversation History** — `OpenRouterClient`, grounded `RagChatService` with prompt-injection defense and citation verification, and `ChatController`.
- [ ] **Phase 6: Security Hardening, Evaluation Suite & Tests** — Rate limiting, CORS, `EvaluationController` + dataset, unit tests, and `WebApplicationFactory` integration tests.

## Planning & Reference Files

- `.planning/PROJECT.md` — Project vision, constraints, and key decisions
- `.planning/REQUIREMENTS.md` — 29 traceable v1 requirements
- `.planning/ROADMAP.md` — 6-phase execution roadmap
- `.planning/ARCHITECTURE.md` — Database schema, pipeline, and security design
- `.planning/STATE.md` — Live GSD state and progress tracking
- `.planning/codebase/` — Analysis of the 4 existing prototype C# files

## Next Step

Run **`/gsd-plan-phase 1`** (or `/clear` then `/gsd-plan-phase 1`) to create the executable task plan for **Phase 1: Project Foundation, Database & Multi-Tenant Core**, and then **`/gsd-execute-phase 1`** to start building `HRKnowledgeBase`.
