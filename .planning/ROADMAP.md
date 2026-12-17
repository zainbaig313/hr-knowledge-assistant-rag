# Roadmap: Multi-Tenant AI-Powered HR Knowledge Management System

## Overview

Build a secure, production-oriented, single-project ASP.NET Core Web API (`HRKnowledgeBase`) on .NET 10 with a single SQLite database (EF Core + FTS5 + BLOB vectors), Hangfire background PDF ingestion, Ollama embeddings, RRF hybrid search, OpenRouter grounded RAG with verifiable citations, and an automated evaluation & test suite.

## Phases

- [ ] **Phase 1: Project Foundation, Database & Multi-Tenant Core** - Single `HRKnowledgeBase` Web API project, SQLite schema (EF Core + FTS5 + vector BLOBs), Options, ProblemDetails, Swagger
- [ ] **Phase 2: Authentication, RBAC & Company/User Management** - JWT + refresh tokens, password hashing, CompanyAdmin/Employee RBAC, self-service company registration, employee CRUD, tenant isolation
- [ ] **Phase 3: PDF Upload, Validation & Hangfire Ingestion Pipeline** - Strict PDF validation, SHA-256 deduplication, GUID file storage, Hangfire background jobs, PdfPig OCR-free extraction, page-preserving chunking
- [ ] **Phase 4: Embeddings, Hybrid Search & RAG Retrieval** - Refactored Ollama `EmbeddingManager`, company-scoped SQLite vector + FTS5 store, RRF (`k=60`) hybrid retriever
- [ ] **Phase 5: OpenRouter LLM, Grounded RAG & Conversation History** - OpenRouter client, prompt-injection defense, no-answer short-circuit, citation verification, `ChatController`
- [ ] **Phase 6: Security Hardening, Evaluation Suite & Tests** - Rate limiting, CORS, evaluation dataset + `EvaluationController`, unit & `WebApplicationFactory` integration tests

## Phase Details

### Phase 1: Project Foundation, Database & Multi-Tenant Core
**Goal**: Establish the single-project ASP.NET Core Web API structure, strongly-typed configuration, centralized ProblemDetails error handling, and unified SQLite database schema.
**Depends on**: Nothing (first phase)
**Requirements**: [ARCH-01, ARCH-02, ARCH-03, ARCH-04]
**Success Criteria** (what must be TRUE):
  1. `dotnet build` succeeds for `HRKnowledgeBase/HRKnowledgeBase.csproj` with zero warnings/errors.
  2. EF Core migrations create the SQLite database including relational tables and `DocumentChunksFts` FTS5 virtual table.
  3. Unhandled exceptions return consistent RFC 7807 `ProblemDetails` JSON without stack traces.
  4. Swagger UI is accessible in Development mode.
**Plans**: TBD

### Phase 2: Authentication, RBAC & Company/User Management
**Goal**: Implement secure JWT + DB refresh token authentication, role-based authorization, company registration, employee management, and strict claim-based tenant isolation.
**Depends on**: Phase 1
**Requirements**: [AUTH-01, AUTH-02, AUTH-03, AUTH-04, AUTH-05, AUTH-06]
**Success Criteria** (what must be TRUE):
  1. Registering a company creates both the `Company` and its `CompanyAdmin` user and returns valid tokens.
  2. Login, refresh token rotation, and logout revocation work end-to-end with hashed passwords.
  3. `Employee` users receive `403 Forbidden` on admin endpoints; `CompanyAdmin` users can manage only their own company's employees.
**Plans**: TBD

### Phase 3: PDF Upload, Validation & Hangfire Ingestion Pipeline
**Goal**: Enable secure PDF uploads with asynchronous Hangfire background processing, OCR-free PdfPig extraction, and page-preserving text chunking.
**Depends on**: Phase 2
**Requirements**: [DOC-01, DOC-02, DOC-03, DOC-04, DOC-05, DOC-06]
**Success Criteria** (what must be TRUE):
  1. Non-PDFs, oversized (>10 MB), >200-page, or duplicate-hash PDFs are rejected with clear `400`/`409` ProblemDetails responses.
  2. Valid uploads return `202 Accepted` and transition asynchronously via Hangfire from `Uploaded` → `Processing` → `Processed` (or `Rejected`/`Failed` for scanned/encrypted/corrupted PDFs).
  3. Extracted chunks persist `CompanyId`, `DocumentId`, original filename, and 1-based page number(s).
**Plans**: TBD

### Phase 4: Embeddings, Hybrid Search & RAG Retrieval
**Goal**: Refactor the existing Ollama `EmbeddingManager` and `VectorStore` into production-ready, company-scoped services supporting RRF hybrid search (cosine + FTS5).
**Depends on**: Phase 3
**Requirements**: [RAG-01, RAG-02, RAG-03]
**Success Criteria** (what must be TRUE):
  1. Processed document chunks receive validated `all-minilm:l6-v2` embeddings and are indexed in both `DocumentChunks` (BLOB) and `DocumentChunksFts` (FTS5).
  2. Hybrid retrieval returns top-K company-scoped chunks ranked by RRF (`k=60`) and filters out results below `MinSimilarityThreshold`.
  3. Queries from Company A never return chunks belonging to Company B.
**Plans**: TBD

### Phase 5: OpenRouter LLM, Grounded RAG & Conversation History
**Goal**: Implement OpenRouter chat completions with strict grounding, prompt-injection defense, verifiable citations, and multi-turn employee conversation management.
**Depends on**: Phase 4
**Requirements**: [RAG-04, RAG-05, RAG-06, CHAT-01, CHAT-02, CHAT-03, CHAT-04]
**Success Criteria** (what must be TRUE):
  1. Asking a supported question returns an answer grounded in retrieved chunks with exact filename, 1-based page number, and excerpt citations.
  2. Asking an unsupported question short-circuits without calling OpenRouter (or returns explicit "not found in uploaded documents") and zero fabricated citations.
  3. Employees can view and delete/archive only their own conversations within their company.
**Plans**: TBD

### Phase 6: Security Hardening, Evaluation Suite & Tests
**Goal**: Harden API security, implement the HR RAG evaluation dataset and endpoint, and verify all critical paths with unit and integration tests.
**Depends on**: Phase 5
**Requirements**: [EVAL-01, EVAL-02, SEC-01, SEC-02, SEC-03, SEC-04]
**Success Criteria** (what must be TRUE):
  1. Rate limiting, CORS, and secret-safe logging are active and verified.
  2. `EvaluationController` runs the curated dataset and reports retrieval hit-rate, citation accuracy, and no-answer accuracy.
  3. `dotnet test` passes all unit and `WebApplicationFactory` integration tests.
**Plans**: TBD

## Progress

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. Project Foundation, Database & Multi-Tenant Core | 0/TBD | Not started | - |
| 2. Authentication, RBAC & Company/User Management | 0/TBD | Not started | - |
| 3. PDF Upload, Validation & Hangfire Ingestion Pipeline | 0/TBD | Not started | - |
| 4. Embeddings, Hybrid Search & RAG Retrieval | 0/TBD | Not started | - |
| 5. OpenRouter LLM, Grounded RAG & Conversation History | 0/TBD | Not started | - |
| 6. Security Hardening, Evaluation Suite & Tests | 0/TBD | Not started | - |
