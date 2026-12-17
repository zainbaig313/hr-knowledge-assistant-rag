# Coding Conventions

**Analysis Date:** 2026-12-17

## Naming Patterns

**Files:**
- Existing source files sit flat in the repository root with inconsistent casing and spelling (`program.cs`, `Embedfing manager.cs`, `RAGreteriver.cs`, `Vectorestore.cs`).
- Name new C# files in `PascalCase` matching the primary type they contain (e.g., `EmbeddingManager.cs`, `RAGRetriever.cs`, `VectorStore.cs`), with no spaces.

**Classes & Types:**
- Use `PascalCase` for public classes, DTOs, and private nested classes: `EmbeddingManager` (`Embedfing manager.cs:9`), `RetrievedDocument` (`RAGreteriver.cs:6`), `RAGRetriever` (`RAGreteriver.cs:21`), `VectorStore` (`Vectorestore.cs:6`), and `EmbeddingResponse` (`Embedfing manager.cs:75`).
- Place types in the global namespace (no `namespace` declarations are currently used in any `.cs` file).

**Methods & Functions:**
- Use `PascalCase` for all methods and local functions: `SplitDocuments` (`program.cs:92`), `GenerateEmbeddingsAsync` (`Embedfing manager.cs:27`), `RetrieveAsync` (`RAGreteriver.cs:34`), `CreateAsync`, `AddDocumentsAsync`, `GetCountAsync`, `SearchAsync`, `SerializeEmbedding`, `DeserializeEmbedding`, `CosineSimilarity` (`Vectorestore.cs`).
- Append the `Async` suffix to all asynchronous methods returning `Task` or `Task<T>`.

**Properties:**
- Use `PascalCase` for public properties: `EmbeddingDimension` (`Embedfing manager.cs:14`), `Id`, `Content`, `Metadata`, `SimilarityScore`, `Distance`, `Rank` (`RAGreteriver.cs:8-18`), `Embeddings` (`Embedfing manager.cs:78`).

**Fields, Parameters & Variables:**
- Prefix private instance fields with `_` followed by `camelCase`, and mark them `readonly`: `_httpClient`, `_modelName` (`Embedfing manager.cs:11-12`), `_vectorStore`, `_embeddingManager` (`RAGreteriver.cs:23-24`), `_connectionString` (`Vectorestore.cs:8`).
- Use `camelCase` for method parameters and local variables: `directoryPath`, `chunkSize`, `chunkOverlap` (`program.cs`), `databasePath`, `queryEmbedding`, `scoreThreshold` (`Vectorestore.cs`).
- Use `camelCase` for anonymous JSON request properties (`model`, `input` in `Embedfing manager.cs:40-44`) and `[JsonPropertyName("...")]` attributes when mapping lowercase JSON keys to `PascalCase` C# properties (`Embedfing manager.cs:77`).

## Code Style

**Formatting:**
- No `.editorconfig`, StyleCop, or automated formatter configuration is present in the repository.
- Use 4-space indentation across all `.cs` files.
- Use Allman brace style (opening `{` on a new line) for classes, methods, loops, `using` blocks, and multi-line `if` statements.
- Single-statement `if` bodies omit braces (`program.cs:97-101`, `Embedfing manager.cs:30-35`, `RAGreteriver.cs:39-43`, `Vectorestore.cs:24-25`).
- Wrap long method signatures, constructor calls, and interpolated strings across multiple lines with 4-space continuation indentation (`program.cs:92-95`, `Embedfing manager.cs:16-18`, `Vectorestore.cs:139-142`).

**Language Features:**
- Use modern C# features consistently:
  - Top-level statements in `program.cs`.
  - Nullable reference types (`int?`, `string?`, `Dictionary<string, object>?`) and null-coalescing assignment (`??=`) in `Embedfing manager.cs:23-24`.
  - Raw string literals (`"""..."""`) for multi-line SQL queries (`Vectorestore.cs:35-42`, `81-84`).
  - `await using` and `using` declarations for disposable resources (`program.cs:181`, `Vectorestore.cs:29`, `76`).
  - `var` for local variables when the right-hand side makes the type obvious; explicit types for primitives, arrays, and loop variables (`int start = 0`, `float[] embedding`).

**Linting:**
- No linter or static analyzer configuration is present.

## Import Organization

**Order:**
1. `System.*` namespaces (`System`, `System.IO`, `System.Collections.Generic`, `System.Net.Http`, `System.Text.Json`, etc.).
2. Third-party namespaces (`UglyToad.PdfPig`, `LangChain.DocumentLoaders`, `Microsoft.Data.Sqlite`).

**Notes:**
- `Vectorestore.cs` omits `System`, `System.IO`, `System.Collections.Generic`, `System.Linq`, and `System.Threading.Tasks` (relying on .NET SDK implicit usings), whereas `program.cs`, `Embedfing manager.cs`, and `RAGreteriver.cs` declare them explicitly.
- Avoid duplicate `using` directives (e.g., `program.cs:3` and `program.cs:8` both import `System.Collections.Generic`).

**Path Aliases:**
- Not applicable (C# project with no `.csproj` path aliases).

## Error Handling

**Patterns:**
- Validate inputs eagerly with guard clauses at the top of public methods and functions—no `try/catch` blocks are used anywhere in the codebase; exceptions propagate to the caller.
- Use `ArgumentNullException.ThrowIfNull(...)` for null reference checks (`Vectorestore.cs:56-57`, `144`).
- Throw `ArgumentException` for invalid arguments (empty/whitespace strings, non-positive limits, mismatched collection lengths, non-finite floats):
  ```csharp
  if (string.IsNullOrWhiteSpace(query))
      throw new ArgumentException("Query cannot be empty.");

  if (topK <= 0)
      throw new ArgumentException("Top K must be greater than zero.");
  ```
  (`RAGreteriver.cs:39-43`; see also `program.cs:97-101`, `Embedfing manager.cs:33-35`, `Vectorestore.cs:59-63`, `98-109`, `146-154`).
- Throw `InvalidOperationException` for invalid runtime or data state (null API payload, embedding dimension mismatch, invalid binary blob length, zero-length vector) (`Embedfing manager.cs:62-64`, `Vectorestore.cs:173-177`, `223-225`, `252-254`).
- Throw `HttpRequestException` when HTTP calls return non-success status codes (`Embedfing manager.cs:51-57`).

## Logging

**Framework:** `System.Console` (`Console.WriteLine`)

**Patterns:**
- Log operational progress and summary counts directly to stdout using interpolated strings (`Embedfing manager.cs:37-38`, `68-70`, `RAGreteriver.cs:45-46`, `58`, `Vectorestore.cs:45-47`, `67`, `122-123`).
- Format search result output in `program.cs:209-225` with section headers (`--- Result {result.Rank} ---`).

## Comments

**When to Comment:**
- Use numbered step comments in orchestration scripts (`// 1. Define directory`, `// Step 1: Split PDF documents into chunks` in `program.cs`).
- Remove commented-out debug blocks before committing (`program.cs:72-87`).

**XML Documentation:**
- Not used anywhere in the codebase (`/// <summary>` comments are absent).

## Function & Class Design

**Constructors & Initialization:**
- Use standard constructor dependency injection for service classes (`EmbeddingManager(HttpClient, string)` in `Embedfing manager.cs:16`, `RAGRetriever(VectorStore, EmbeddingManager)` in `RAGreteriver.cs:26`).
- Use a `private` constructor paired with a `public static async Task<T> CreateAsync(...)` factory method when initialization requires async I/O (`VectorStore.CreateAsync` in `Vectorestore.cs:10-50`).

**Parameters:**
- Provide sensible default parameter values for configuration options (`modelName = "all-minilm:l6-v2"`, `databasePath = "./data/rag.sqlite3"`, `topK = 5`, `scoreThreshold = -2.0f`, `chunkSize = 1000`, `chunkOverlap = 200`).
- Accept `IReadOnlyList<T>` or `IEnumerable<T>` for read-only collection inputs (`IReadOnlyList<string> texts`, `IReadOnlyList<Document> documents`, `IEnumerable<Document> documents`).

**Return Values:**
- Return `Array.Empty<float[]>()` for empty inputs when appropriate (`Embedfing manager.cs:30-31`) rather than `null`.
- Return concrete `List<RetrievedDocument>` or `float[][]` from async query/generation methods.

## Module Design

**Exports:**
- One primary public class per service file, with `RAGreteriver.cs` also defining its return DTO `RetrievedDocument` in the same file (`RAGreteriver.cs:6-19`).
- Helper methods (`SerializeEmbedding`, `DeserializeEmbedding`, `CosineSimilarity` in `Vectorestore.cs:207-258`) are `private static`.

**Barrel Files:**
- Not applicable (C#).

---

*Convention analysis: 2026-12-17*
