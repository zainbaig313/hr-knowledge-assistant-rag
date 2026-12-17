# Requirements: Multi-Tenant AI-Powered HR Knowledge Management System

**Defined:** 2026-12-17
**Core Value:** Every answer must be strictly grounded in the authenticated company's uploaded PDF documents with verifiable citations (filename + page number), never fabricating facts or leaking data across tenants.

## v1 Requirements

### Architecture & Foundation

- [ ] **ARCH-01**: Single ASP.NET Core Web API project created via `dotnet new webapi -o HRKnowledgeBase` (.NET 10) with folder/namespace organization
- [ ] **ARCH-02**: Single SQLite database combining EF Core entities, SQLite FTS5 virtual table, and BLOB vector storage
- [ ] **ARCH-03**: Strongly-typed Options pattern (`JwtOptions`, `OllamaOptions`, `OpenRouterOptions`, `DocumentUploadOptions`, `RagOptions`) with no hardcoded secrets
- [ ] **ARCH-04**: Centralized exception handling returning RFC 7807 `ProblemDetails` without leaking stack traces, plus Swagger/OpenAPI documentation

### Authentication, Authorization & Multi-Tenancy

- [ ] **AUTH-01**: Self-service company registration (`POST /api/auth/register-company`) creating a `Company` and its initial `CompanyAdmin` user atomically
- [ ] **AUTH-02**: Secure password hashing (ASP.NET Core `PasswordHasher<User>`) and login (`POST /api/auth/login`) issuing short-lived JWT access tokens (15–30 min) and DB-backed refresh tokens (7 days)
- [ ] **AUTH-03**: Refresh token rotation (`POST /api/auth/refresh`), logout revocation (`POST /api/auth/logout`), and current user profile (`GET /api/auth/me`)
- [ ] **AUTH-04**: Role-based authorization (`CompanyAdmin`, `Employee`) enforced via ASP.NET Core policies on all protected endpoints
- [ ] **AUTH-05**: Company & Employee management endpoints (`CompaniesController`, `UsersController`) allowing `CompanyAdmin` to view/update their company and create/list/update/deactivate employees within their company
- [ ] **AUTH-06**: Strict server-side tenant isolation deriving `CompanyId` exclusively from authenticated JWT claims and enforcing `CompanyId` filtering at service and data-access layers

### PDF Document Management & Ingestion

- [ ] **DOC-01**: PDF-only upload (`POST /api/documents`) validating `.pdf` extension, `application/pdf` MIME type, `%PDF-` file signature, 10 MB max size, and 200 max pages
- [ ] **DOC-02**: Secure local file storage using generated GUID filenames (never user-supplied paths) and SHA-256 duplicate detection per company
- [ ] **DOC-03**: Document management endpoints (`GET /api/documents`, `GET /api/documents/{id}`, `GET /api/documents/{id}/status`, `DELETE /api/documents/{id}`) scoped to `CompanyId`
- [ ] **DOC-04**: Hangfire background job processing transitioning document status (`Uploaded` → `Processing` → `Processed` / `Failed` / `Rejected`)
- [ ] **DOC-05**: OCR-free `UglyToad.PdfPig` page-by-page extraction handling valid, scanned (rejected), empty-page, corrupted (failed), password-protected (rejected), mixed text/scanned (warnings recorded), and insufficient-text PDFs
- [ ] **DOC-06**: Reusable paragraph/sentence-aware `TextChunker` with configurable size/overlap, avoiding empty chunks and preserving `CompanyId`, `DocumentId`, original filename, and 1-based page numbers (including multi-page spans)

### Embeddings, Hybrid Search & RAG

- [ ] **RAG-01**: Refactored `EmbeddingManager` calling Ollama `/api/embed` (`all-minilm:l6-v2` configurable) with `CancellationToken`, dimension validation, and graceful handling of Ollama unavailability/timeouts
- [ ] **RAG-02**: Company-scoped SQLite vector & FTS5 store persisting chunk BLOB embeddings and FTS5 index rows, avoiding duplicate embedding generation for already-processed documents
- [ ] **RAG-03**: Hybrid search combining cosine similarity and SQLite FTS5 BM25 via Reciprocal Rank Fusion (`k=60`), configurable `TopK=5`, `MinSimilarityThreshold=0.30`, and duplicate chunk handling
- [ ] **RAG-04**: OpenRouter chat completion client (`HttpClient` + `IOptions<OpenRouterOptions>`, default `recursive/flint-v1.1:free`) with configurable endpoint, model, temperature, and max tokens
- [ ] **RAG-05**: Grounded RAG workflow short-circuiting when no relevant chunks pass threshold, treating retrieved chunks as untrusted data (prompt-injection defense), and never fabricating facts or citations
- [ ] **RAG-06**: Verifiable source citations on every answer containing original PDF filename, 1-based page number(s), and extracted chunk excerpt

### Conversation Management

- [ ] **CHAT-01**: Employees can ask questions (`POST /api/chat/ask`) in a new or existing conversation, persisted with `CompanyId` and `UserId`
- [ ] **CHAT-02**: Employees can list their own conversations (`GET /api/chat/conversations`) and view messages + citations (`GET /api/chat/conversations/{id}`)
- [ ] **CHAT-03**: Employees can delete/archive their own conversations (`DELETE /api/chat/conversations/{id}`)
- [ ] **CHAT-04**: Strict user + company ownership checks preventing IDOR across users or companies

### Evaluation & Security Hardening

- [ ] **EVAL-01**: Curated HR RAG evaluation dataset (questions with expected answers, source PDF names, page numbers, and no-answer cases)
- [ ] **EVAL-02**: `EvaluationController` (`CompanyAdmin` only) running deterministic evaluation (retrieval hit-rate, citation match, no-answer handling) + optional LLM-as-judge faithfulness check
- [ ] **SEC-01**: ASP.NET Core rate limiting, CORS policy, request size limits, and HTTPS redirection
- [ ] **SEC-02**: Secret-safe structured logging (no passwords, JWTs, or API keys logged) and DTO-only API contracts
- [ ] **SEC-03**: Unit tests for chunking, RRF fusion, cosine similarity, PDF validation, and tenant isolation
- [ ] **SEC-04**: Integration tests (`WebApplicationFactory`) for auth, RBAC, multi-tenant isolation, document upload, and chat/RAG flows

## Out of Scope

| Feature | Reason |
|---------|--------|
| Frontend UI | Backend APIs only for v1 |
| OCR (Tesseract / Azure Vision) | Explicitly excluded; text-extractable PDFs only |
| Non-PDF formats (DOCX, TXT) | PDF-only requirement |
| Separate .NET class library projects | Single-project constraint |
| External vector DB (Qdrant/Pinecone) | Single SQLite DB architecture |

## Traceability

| Requirement | Phase | Status |
|-------------|-------|--------|
| ARCH-01, ARCH-02, ARCH-03, ARCH-04 | Phase 1 | Pending |
| AUTH-01, AUTH-02, AUTH-03, AUTH-04, AUTH-05, AUTH-06 | Phase 2 | Pending |
| DOC-01, DOC-02, DOC-03, DOC-04, DOC-05, DOC-06 | Phase 3 | Pending |
| RAG-01, RAG-02, RAG-03 | Phase 4 | Pending |
| RAG-04, RAG-05, RAG-06, CHAT-01, CHAT-02, CHAT-03, CHAT-04 | Phase 5 | Pending |
| EVAL-01, EVAL-02, SEC-01, SEC-02, SEC-03, SEC-04 | Phase 6 | Pending |

**Coverage:**
- v1 requirements: 29 total
- Mapped to phases: 29
- Unmapped: 0

---
*Requirements defined: 2026-12-17*
*Last updated: 2026-12-17 after initialization*
