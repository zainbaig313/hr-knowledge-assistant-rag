# Multi-Tenant RAG-Powered HR Knowledge Management System

A production-oriented, multi-tenant **Retrieval-Augmented Generation (RAG)** HR Knowledge Management System built with **ASP.NET Core Web API (.NET 10, C#)** and **Next.js (App Router, JavaScript)**. Companies upload their internal HR policies, SOPs, and employment contracts as PDFs, and employees ask natural-language questions to receive RAG-grounded AI answers strictly based on their company's documents—complete with verifiable source citations (original PDF filename, 1-based page number, and extracted excerpt).

---

## Application Workflow

### 1. Register Company Workspace
A company administrator registers a new organization and initial admin account. This atomically creates an isolated tenant (`CompanyId`) and issues a short-lived JWT access token (held in memory) plus an `HttpOnly` refresh cookie.

![Register Company Workspace](./Register-screen.png)

### 2. Manage Team & Roles
Company administrators manage employees (`Employee` or `CompanyAdmin`) within their tenant, including creating accounts with temporary passwords, editing roles, and deactivating access.

![Team Dashboard](./team-dashboard.png)

![Add Team Member Modal](./Add-team-pop-up.png)

### 3. Upload & Process HR PDFs
Admins upload text-extractable PDFs (`.pdf`, max 10 MB, max 200 pages). Files are validated for MIME type, `%PDF-` signature, and SHA-256 duplicate prevention, then processed asynchronously via **Hangfire** (`Uploaded` → `Processing` → `Processed` / `Rejected` / `Failed`).

![Documents Dashboard](./DOcument-dashboard.png)

![Document Processing Details](./documnet-processing-popup.png)

### 4. Ask Questions with Grounded Citations
Employees query their company's HR knowledge base. Every answer is grounded strictly in retrieved PDF chunks and includes expandable citations showing the source filename, 1-based page span, and excerpt. If no relevant context exists, the system short-circuits without fabricating answers.

![AI Response with Document Citations](./Ai-resopnse-with-document-citiation.png)

---

## Backend Architecture (`HRKnowledgeBase/`)

- **Framework**: Single-project ASP.NET Core Web API (`.NET 10.0`, C#), layered with thin Controllers, Services, Middleware (`ProblemDetails`), and Options pattern.
- **Database (`SQLite`)**:
  - **Single SQLite database (`hrkb.db`, WAL mode)** managed by **EF Core** for relational entities (`Companies`, `Users`, `RefreshTokens`, `Documents`, `DocumentChunks`, `Conversations`, `Messages`, `MessageCitations`).
  - **Vector Storage**: Chunk embeddings (`float[]`) are serialized as little-endian binary `BLOB`s in `DocumentChunks`.
  - **Keyword Search**: SQLite **FTS5** virtual table (`DocumentChunksFts`) synchronized transactionally on chunk insert/delete.
  - **Background Jobs**: Hangfire (`Hangfire.AspNetCore` + `Hangfire.Storage.SQLite` in `hrkb-hangfire.db`) for async PDF ingestion.
- **PDF Extraction & Chunking**:
  - **Extraction**: `PdfPig` (`UglyToad.PdfPig`) extracts text page-by-page without OCR, preserving 1-based page numbers and flagging/rejecting scanned, empty, encrypted, or corrupted PDFs.
  - **Chunking**: Custom paragraph/sentence-aware `TextChunker` (`ChunkSize = 1000`, `ChunkOverlap = 200`) retaining `CompanyId`, `DocumentId`, filename, and page metadata.
- **Embedding Model (`Ollama`)**:
  - Local **Ollama** (`http://localhost:11434/api/embed`) using **`all-minilm:l6-v2`** (384-dimensional vectors, configurable via `OllamaOptions`).
- **Hybrid Retrieval & Matching**:
  - Combines **Cosine Similarity** (`MinSimilarityThreshold = 0.30`) over company-scoped `BLOB` vectors with **SQLite FTS5 BM25** keyword search.
  - Fuses rankings using **Reciprocal Rank Fusion (RRF, `k = 60`)** and returns the top `5` chunks (`TopK = 5`).
- **LLM Answer Generation (`OpenRouter`)**:
  - OpenAI-compatible chat completions via `https://openrouter.ai/api/v1` using **`recursive/flint-v1.1:free`** (configurable via `OpenRouterOptions`: model, temperature `0.1`, max tokens `1024`, reasoning enabled).
  - Enforces prompt-injection defense (`<retrieved_context>` treated as untrusted data) and verifies `[Source N]` citations against database records.
- **Security & Multi-Tenancy**:
  - `ICurrentTenantService` derives `CompanyId` and `UserId` strictly from JWT claims—never client input.
  - `HttpOnly` refresh cookie (`hrkb_refresh_token`), `PasswordHasher<User>`, fixed-window rate limiting (`100 req/min`), CORS with credentials, and daily file logging in `HRKnowledgeBase/Logs/`.

*(For a deep-dive technical audit of every backend & frontend file and design trade-off, see [detail.md](./detail.md).)*

---

## How to Run Locally

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js 20+](https://nodejs.org/) (tested on `v22.17.1`)
- [Ollama](https://ollama.com/) running locally with the embedding model:
  ```powershell
  ollama pull all-minilm:l6-v2
  ```
- An [OpenRouter](https://openrouter.ai/) API key

### 1. Configure & Start the Backend (`HRKnowledgeBase/`)
```powershell
cd HRKnowledgeBase
dotnet user-secrets init
dotnet user-secrets set "Jwt:SigningKey" "REPLACE_WITH_A_32_PLUS_CHAR_SECRET_KEY"
dotnet user-secrets set "OpenRouter:ApiKey" "YOUR_OPENROUTER_API_KEY"
dotnet test
dotnet run
```
- Backend runs on `http://localhost:5105` (Swagger UI at `http://localhost:5105/swagger`).

### 2. Start the Frontend (`hr-knowledge-frontend/`)
```powershell
cd hr-knowledge-frontend
npm install
npm run dev
```
- Ensure `hr-knowledge-frontend/.env.local` contains `NEXT_PUBLIC_API_BASE_URL=http://localhost:5105`.
- Open `http://localhost:3000` in your browser.

---

## Disclaimer

This project was built with the assistance of AI tools for architecture planning, code generation, and documentation.

