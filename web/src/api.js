// All calls go through /api so the Vite dev proxy (or a reverse proxy in production) forwards them.
async function readJson(response) {
  const body = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(body.error || `Request failed (${response.status})`);
  return body;
}

export async function listDocuments() {
  return readJson(await fetch('/api/documents'));
}

export async function uploadDocument(file) {
  const form = new FormData();
  form.append('file', file);
  return readJson(await fetch('/api/documents', { method: 'POST', body: form }));
}

export async function deleteDocument(id) {
  const response = await fetch(`/api/documents/${id}`, { method: 'DELETE' });
  if (!response.ok && response.status !== 404) throw new Error(`Delete failed (${response.status})`);
}

export async function ask(question) {
  return readJson(
    await fetch('/api/ask', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ question }),
    })
  );
}
