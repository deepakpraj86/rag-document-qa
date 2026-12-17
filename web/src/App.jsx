import { useEffect, useState } from 'react';
import { ask, deleteDocument, listDocuments, uploadDocument } from './api.js';

export default function App() {
  const [documents, setDocuments] = useState([]);
  const [status, setStatus] = useState('');
  const [question, setQuestion] = useState('');
  const [answer, setAnswer] = useState(null);
  const [busy, setBusy] = useState(false);

  async function refresh() {
    setDocuments(await listDocuments());
  }

  useEffect(() => {
    refresh().catch((e) => setStatus(e.message));
  }, []);

  async function handleUpload(event) {
    const file = event.target.files[0];
    event.target.value = '';
    if (!file) return;
    setBusy(true);
    setStatus(`Indexing ${file.name}...`);
    try {
      const info = await uploadDocument(file);
      setStatus(`Indexed ${info.source} into ${info.chunkCount} chunks.`);
      await refresh();
    } catch (e) {
      setStatus(e.message);
    } finally {
      setBusy(false);
    }
  }

  async function handleDelete(id) {
    await deleteDocument(id);
    await refresh();
  }

  async function handleAsk(event) {
    event.preventDefault();
    if (!question.trim()) return;
    setBusy(true);
    setAnswer(null);
    try {
      setAnswer(await ask(question.trim()));
    } catch (e) {
      setStatus(e.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <main>
      <h1>Document Q&amp;A</h1>
      <p className="note">
        Personal demo. Answers come only from the documents you upload, and the model runs locally through Ollama by default.
      </p>

      <section>
        <h2>1. Upload documents</h2>
        <input type="file" accept=".txt,.md,text/plain,text/markdown" onChange={handleUpload} disabled={busy} />
        {status && <p className="status">{status}</p>}
        {documents.length === 0 ? (
          <p className="muted">No documents yet.</p>
        ) : (
          <ul className="docs">
            {documents.map((d) => (
              <li key={d.id}>
                <span>{d.source}</span> <span className="muted">({d.chunkCount} chunks)</span>{' '}
                <button onClick={() => handleDelete(d.id)} disabled={busy}>Remove</button>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section>
        <h2>2. Ask a question</h2>
        <form onSubmit={handleAsk}>
          <input
            type="text"
            value={question}
            onChange={(e) => setQuestion(e.target.value)}
            placeholder="What does the document say about...?"
            maxLength={1000}
            disabled={busy}
          />
          <button type="submit" disabled={busy || documents.length === 0}>Ask</button>
        </form>
        {busy && <p className="muted">Working...</p>}
        {answer && (
          <div className="answer">
            <p>{answer.text}</p>
            {answer.citations.length > 0 && (
              <>
                <h3>Sources</h3>
                <ol>
                  {answer.citations.map((c) => (
                    <li key={`${c.source}-${c.chunkIndex}-${c.number}`}>
                      <strong>{c.source}</strong>, chunk {c.chunkIndex + 1}
                      <blockquote>{c.excerpt}</blockquote>
                    </li>
                  ))}
                </ol>
              </>
            )}
          </div>
        )}
      </section>
    </main>
  );
}
