# Technology Stack

**Analysis Date:** 2026-12-17

## Languages

**Primary:**
- C# (modern C# with top-level statements, raw string literals, nullable reference types) - All application source files (`program.cs`, `Embedfing manager.cs`, `Vectorestore.cs`, `RAGreteriver.cs`)

**Secondary:**
- SQL (SQLite dialect) - Inline DDL and DML queries for table creation, inserts, counts, and full-table scans in `Vectorestore.cs`

## Runtime

**Environment:**
- .NET (console application; `.NET SDK 10.0.402` installed in environment, no `.csproj` or `global.json` in repository to pin target framework)

**Package Manager:**
- NuGet (referenced via third-party `using` directives, though no `.csproj` project file is committed)
- Lockfile: Missing (`packages.lock.json` and `.csproj` are not present)

## Frameworks

**Core:**
- .NET Base Class Library (`System.Net.Http`, `System.Net.Http.Json`, `System.Text.Json`, `System.Buffers.Binary`, `System.IO`) - HTTP client, JSON serialization, binary float encoding, and filesystem I/O across `program.cs`, `Embedfing manager.cs`, and `Vectorestore.cs`

**Testing:**
- Not detected - No test framework, test project, or test files exist in the repository

**Build/Dev:**
- Not detected - No `.csproj`, `.sln`, `Directory.Build.props`, or build scripts exist in the repository

## Key Dependencies

**Critical:**
- `UglyToad.PdfPig` - PDF file loading, metadata extraction (`PdfDocument.Open`), and reading-order page text extraction (`ContentOrderTextExtractor.GetText`) in `program.cs`
- `LangChain.DocumentLoaders` - Provides the `Document` model (`PageContent`, `Metadata`) used for PDF pages, text chunks, and vector store ingestion in `program.cs` and `Vectorestore.cs`
- `Microsoft.Data.Sqlite` - SQLite database connectivity (`SqliteConnection`, `SqliteConnectionStringBuilder`, `SqliteType`) for persisting document content, JSON metadata, and binary embedding blobs in `Vectorestore.cs`

**Infrastructure:**
- `System.Net.Http.Json` - JSON HTTP request/response helpers (`PostAsJsonAsync`, `ReadFromJsonAsync`) for communicating with Ollama in `Embedfing manager.cs`
- `System.Text.Json` - Metadata serialization/deserialization (`JsonSerializer`) in `Vectorestore.cs` and JSON property mapping (`[JsonPropertyName]`) in `Embedfing manager.cs`
- `System.Buffers.Binary` - Little-endian IEEE 754 `float[]` serialization/deserialization for SQLite `BLOB` storage in `Vectorestore.cs`

## Configuration

**Environment:**
- No environment variables or `.env` files are used; configuration is hardcoded as default parameters in source files:
  - PDF input directory: `"./data/pdf"` in `program.cs`
  - Chunking parameters: `chunkSize = 1000`, `chunkOverlap = 200`, separators `["\n\n", "\n", " ", ""]` in `program.cs`
  - Ollama base URL: `"http://localhost:11434/"` and model `"all-minilm:l6-v2"` in `Embedfing manager.cs`
  - SQLite database path: `"./data/rag.sqlite3"` in `Vectorestore.cs`
  - Retrieval defaults: `topK = 5`, `scoreThreshold = -2.0f` in `RAGreteriver.cs`

**Build:**
- Missing - No `.csproj` or `.sln` file is present to define NuGet package versions, target framework, or compiler options

## Platform Requirements

**Development:**
- .NET SDK capable of compiling C# top-level statements and raw string literals (`"""`, C# 11+)
- Local Ollama instance running on `http://localhost:11434/` with the `all-minilm:l6-v2` embedding model pulled
- Local `./data/pdf` directory containing `*.pdf` files for ingestion

**Production:**
- Not configured (local console script/prototype only; no containerization, hosting manifest, or deployment configuration)

---

*Stack analysis: 2026-12-17*
