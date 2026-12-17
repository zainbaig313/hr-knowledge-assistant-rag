# Testing Patterns

**Analysis Date:** 2026-12-17

## Test Framework

**Runner:**
- Not detected — there is no test framework, test project, or `.csproj` file in the repository.

**Assertion Library:**
- Not detected.

**Run Commands:**
```text
No test runner is configured. Verification is currently manual by running `program.cs`.
```

## Test File Organization

**Location:**
- No test files (`*Test*.cs`, `*Spec*.cs`) exist in the repository.

**Naming:**
- Not established. When adding tests, place a separate xUnit/NUnit/MSTest project (e.g., `RAG.Tests/`) alongside the main project and name test files `{ClassName}Tests.cs` (e.g., `VectorStoreTests.cs`, `EmbeddingManagerTests.cs`, `RAGRetrieverTests.cs`).

**Structure:**
```text
Not applicable (no test suite exists).
```

## Test Structure

**Suite Organization:**
- Not applicable — no existing tests in the codebase.

**Patterns:**
- Not applicable.

## Mocking

**Framework:** Not detected.

**Current Testability & Mocking Surface:**
- `EmbeddingManager` (`Embedfing manager.cs:16-25`) accepts an `HttpClient` via constructor injection, which allows unit testing HTTP calls against Ollama (`api/embed`) using a custom `HttpMessageHandler` without network access.
- `VectorStore` (`Vectorestore.cs:18-19`) accepts `string databasePath` in `VectorStore.CreateAsync(string databasePath = "./data/rag.sqlite3")`, allowing tests to pass an isolated temporary file path. Note that passing `":memory:"` will not create an in-memory SQLite database because `Path.GetFullPath(databasePath)` (`Vectorestore.cs:21`) resolves it to a filesystem path.
- `RAGRetriever` (`RAGreteriver.cs:26-32`) depends directly on concrete `VectorStore` and `EmbeddingManager` classes rather than interfaces, which prevents standard interface mocking without refactoring or wrapping.
- `SplitDocuments` (`program.cs:92-164`) is a `static` local function inside top-level `program.cs`, making it unreachable from an external test project until extracted into a public class.

**What to Mock (recommended when adding tests):**
- `HttpMessageHandler` inside `HttpClient` for `EmbeddingManager.GenerateEmbeddingsAsync` (to avoid requiring a live Ollama instance at `http://localhost:11434/`).

**What NOT to Mock:**
- `VectorStore` SQLite operations — test against a real temporary SQLite file to verify schema creation, binary float serialization (`SerializeEmbedding`/`DeserializeEmbedding`), and `CosineSimilarity` scoring.

## Fixtures and Factories

**Test Data:**
- Not detected. No test fixtures, factories, or sample PDFs are checked into the repository (pipeline expects PDFs in `./data/pdf` at `program.cs:12`).

**Location:**
- Not applicable.

## Coverage

**Requirements:** None enforced.

**View Coverage:**
```text
Not configured.
```

## Test Types

**Unit Tests:**
- Not implemented. Key targets for unit testing are `SplitDocuments` (`program.cs:92-164`), `EmbeddingManager.GenerateEmbeddingsAsync` (`Embedfing manager.cs:27-73`), `RAGRetriever.RetrieveAsync` (`RAGreteriver.cs:34-60`), and `VectorStore` validation/math helpers (`Vectorestore.cs:52-258`).

**Integration Tests:**
- Not implemented. Currently exercised manually end-to-end via `program.cs` against `./data/pdf`, Ollama (`http://localhost:11434/`), and `./data/rag.sqlite3`.

**E2E Tests:**
- Not used.

## Common Patterns

**Async Testing:**
- Not established (all service methods—`GenerateEmbeddingsAsync`, `RetrieveAsync`, `VectorStore.CreateAsync`, `AddDocumentsAsync`, `GetCountAsync`, `SearchAsync`—are `async Task` / `async Task<T>` and will require `async Task` test methods).

**Error Testing:**
- Not established. Service methods throw `ArgumentNullException`, `ArgumentException`, `InvalidOperationException`, and `HttpRequestException` on invalid inputs or failed responses.

---

*Testing analysis: 2026-12-17*
