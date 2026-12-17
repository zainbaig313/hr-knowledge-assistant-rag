# Multi-Tenant AI-Powered HR Knowledge Management System

## What This Is

A production-oriented, multi-tenant HR Knowledge Management System backend built as a single ASP.NET Core Web API (.NET 10, C#) using Retrieval-Augmented Generation (RAG). Companies upload internal HR policies, SOPs, and employment contracts as PDFs, and employees ask natural-language questions to receive grounded AI answers with exact source citations (original PDF filename, 1-based page number, and extracted excerpt).

## Core Value

Every answer must be strictly grounded in the authenticated company's uploaded PDF documents with verifiable citations (filename + page number), never fabricating facts or leaking data across tenants.

## Requirements

### Validated

- ✓ Initial RAG prototype exists in root helper files (`program.cs`, `Embedfing manager.cs`, `Vectorestore.cs`, `RAGreteriver.cs`) — existing (to be refactored into `HRKnowledgeBase`)

### Active

- [ ] **ARCH-01..04**: Single ASP.NET Core Web API project (`HRKnowledgeBase`) with single SQLite DB (EF Core + FTS5 + BLOB vectors), Options pattern, and ProblemDetails error handling
- [ ] **AUTH-01..06**: JWT + DB-backed refresh token auth, secure password hashing, logout revocation, CompanyAdmin & Employee RBAC, and strict server-side CompanyId tenant isolation
- [ ] **DOC-01..06**: PDF-only upload validation (extension, MIME, magic bytes, 10 MB / 200 pages, SHA-256 deduplication), Hangfire background ingestion, PdfPig OCR-free extraction (handling scanned/empty/corrupted/encrypted/mixed PDFs), and page-preserving text chunking
- [ ] **RAG-01..06**: Ollama embedding generation (`all-minilm:l6-v2`) with dimension validation, company-scoped Hybrid Search (Cosine + SQLite FTS5 via RRF `k=60`, `TopK=5`, `MinSimilarity=0.30`), OpenRouter LLM generation (`recursive/flint-v1.1:free` configurable) with prompt-injection defense and no-answer short-circuit
- [ ] **CHAT-01..04**: Multi-turn employee conversations isolated by user and company, with persisted messages, citations, and user-initiated delete/archive
- [ ] **EVAL-01..02**: Curated HR RAG evaluation dataset and CompanyAdmin evaluation endpoint (deterministic retrieval/citation/no-answer checks + optional LLM-as-judge)
- [ ] **SEC-01..04**: Rate limiting, CORS, request size limits, IDOR/path-traversal protection, and unit + integration tests

### Out of Scope

- Frontend UI — Backend APIs only for v1
- OCR (Optical Character Recognition) — Explicitly excluded; scanned PDFs without extractable text are rejected or flagged
- Non-PDF file formats (DOCX, TXT, images) — PDF uploads only
- Multiple .NET projects / separate class libraries — Single `HRKnowledgeBase` webapi project constraint
- External vector databases (Qdrant, Pinecone, etc.) — SQLite single-DB architecture

## Context

- **SDK**: .NET 10.0.402 installed on Windows.
- **Existing Codebase**: Four prototype C# files in repo root (`program.cs`, `Embedfing manager.cs`, `Vectorestore.cs`, `RAGreteriver.cs`) using `UglyToad.PdfPig`, `Microsoft.Data.Sqlite`, and Ollama `/api/embed`. Mapped in `.planning/codebase/`.
- **LLM & Embeddings**: Local Ollama (`http://localhost:11434`, `all-minilm:l6-v2`) for embeddings; OpenRouter (`https://openrouter.ai/api/v1`, `recursive/flint-v1.1:free` configurable) for chat completions.

## Constraints

- **Single Project**: Exactly one .NET project created via `dotnet new webapi -o HRKnowledgeBase`
- **No OCR**: PdfPig text extraction only; scanned/empty PDFs must be detected and rejected/warned
- **Tenant Isolation**: `CompanyId` derived strictly from authenticated JWT claims, never trusted from client input
- **Secrets**: No hardcoded API keys, passwords, or JWT secrets
- **Approval Gate**: No implementation until requirements, architecture, and roadmap are explicitly approved

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Single SQLite DB (EF Core + FTS5 + vector BLOBs) | Atomic transactions, simple backup, compatible with existing `VectorStore` | — Pending |
| Self-service company registration + Admin direct employee creation | Simple onboarding without email-server dependency | — Pending |
| Hangfire background jobs for PDF ingestion | Prevents HTTP timeouts on large PDFs/Ollama calls; supports `Uploaded -> Processing -> Processed/Failed/Rejected` | — Pending |
| 10 MB max PDF, 200 max pages, SHA-256 duplicate rejection | Protects memory/CPU and avoids redundant embeddings | — Pending |
| JWT (15-30 min) + DB Refresh Token (7 days) with logout revocation | Secure stateless access with revocable sessions | — Pending |
| RRF (`k=60`) over Cosine + FTS5, `TopK=5`, `MinSimilarity=0.30` | Combines semantic + exact keyword matching; filters noise before LLM | — Pending |
| Deterministic + optional LLM-as-judge evaluation | Fast, zero-cost baseline checks with optional faithfulness scoring | — Pending |
| Indefinite conversation retention + user delete/archive | Preserves history while giving employees control | — Pending |

## Evolution

This document evolves at phase transitions and milestone boundaries.

**After each phase transition** (via `/gsd-transition`):
1. Requirements invalidated? → Move to Out of Scope with reason
2. Requirements validated? → Move to Validated with phase reference
3. New requirements emerged? → Add to Active
4. Decisions to log? → Add to Key Decisions
5. "What This Is" still accurate? → Update if drifted

**After each milestone** (via `/gsd-complete-milestone`):
1. Full review of all sections
2. Core Value check — still the right priority?
3. Audit Out of Scope — reasons still valid?
4. Update Context with current state

---
*Last updated: 2026-12-17 after initialization*
