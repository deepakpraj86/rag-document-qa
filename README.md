# Document Q&A with RAG (ASP.NET Core + Semantic Kernel)

Upload `.txt` or `.md` files, ask questions about them, and get answers that cite the exact chunks they came from.

This is a **personal project** built to learn and show a retrieval-augmented generation (RAG) pipeline end to end.

**Status:** the API, the front end and the 23 tests are built and pass. **It has not yet been run against a live model.**
Ollama was not installed on the machine it was built on, so the Ollama and Azure OpenAI paths are untested. The tests use fake model services. It is not production software: there is no authentication, the vector index lives in memory, and it has not been load tested.

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        UI[React front end<br/>upload · ask · sources]
    end
    subgraph API[ASP.NET Core API]
        Ingest[Ingestion<br/>TextChunker → embed]
        Store[(In-memory<br/>vector store)]
        QA[Q&A service<br/>retrieve → prompt → cite]
    end
    subgraph Models[Semantic Kernel]
        Emb[Embedding model]
        Chat[Chat model]
    end
    Ollama[(Ollama<br/>local, default)]
    Azure[(Azure OpenAI<br/>optional)]

    UI -- "/api/documents" --> Ingest
    Ingest --> Emb --> Store
    UI -- "/api/ask" --> QA
    QA -- question vector --> Emb
    QA -- top-k chunks --> Store
    QA -- numbered sources --> Chat
    Emb -.-> Ollama
    Chat -.-> Ollama
    Emb -.-> Azure
    Chat -.-> Azure
```

**Ingestion.** Text is normalised, split into ~800-character chunks with 120 characters of overlap, and broken on word boundaries. Each chunk is embedded and stored with its source file name and chunk number.

**Question answering.** The question is embedded and matched against all chunks by cosine similarity. Chunks scoring below `Rag:MinScore` are dropped. If nothing is left, the API says so without calling the chat model. Otherwise the top chunks are sent as numbered sources, and the model is told to cite them as `[1]`, `[2]` and to refuse to answer from outside knowledge. The response includes the answer plus the cited sources with excerpts and scores.

## Stack

- .NET 8, ASP.NET Core minimal APIs
- Microsoft.SemanticKernel 1.83 with the Ollama and Azure OpenAI connectors
- xUnit, `WebApplicationFactory` for HTTP-level tests
- React 18 with Vite (no CDNs; everything is bundled locally)
- GitHub Actions: build and test the API, and build the front end

## Setup

### Prerequisites

- .NET 8 SDK
- Node.js 20 or later
- [Ollama](https://ollama.com) running locally, with two models pulled:

```bash
ollama pull llama3.2
ollama pull nomic-embed-text
```

### Run the API

```bash
dotnet run --project src/RagDocumentQa.Api
```

By default the API uses Ollama at `http://localhost:11434`. Change the models in `src/RagDocumentQa.Api/appsettings.json` under `Ollama`.

### Run the front end

```bash
cd web
npm install
npm run dev
```

Open http://localhost:5173. Requests to `/api` are proxied to the API. If the API runs on a different port, set `API_URL` before `npm run dev`.

### Use Azure OpenAI instead (optional)

Set `Models:Provider` to `AzureOpenAI` and fill in the `AzureOpenAI` section, except for the key. **Never put the key in a committed file.** Set it with user-secrets or an environment variable:

```bash
cd src/RagDocumentQa.Api
dotnet user-secrets set "AzureOpenAI:ApiKey" "<your-key>"
```

or

```bash
export AzureOpenAI__ApiKey="<your-key>"
```

### Run the tests

```bash
dotnet test
```

The tests use fake embedding and chat services, so they do not need Ollama or Azure. They cover chunking, cosine ranking, citation numbering, the no-match path, and the HTTP endpoints.

## API

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/health` | Liveness check |
| GET | `/api/documents` | List uploaded documents |
| POST | `/api/documents` | Upload a `.txt` or `.md` file (multipart `file`, max 1 MB) |
| DELETE | `/api/documents/{id}` | Remove a document and its chunks |
| POST | `/api/ask` | Body `{ "question": "..." }`. Returns `{ text, citations[] }` |

## Scope and known limits

- **Not tested against a live model in this repository's CI.** CI uses the fake services. Running the real Ollama or Azure path is a manual step.
- Vectors are kept in memory and are lost on restart. A real deployment would use a vector database such as Qdrant, pgvector or Azure AI Search.
- Only plain text and Markdown are supported. PDFs and Word files would need a parser.
- Retrieval is plain vector search. There is no reranking, hybrid keyword search or evaluation set.
- No authentication, rate limiting or per-user isolation.
