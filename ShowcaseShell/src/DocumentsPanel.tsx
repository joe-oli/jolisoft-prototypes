import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import styles from './DocumentsPanel.module.css'

type Document = { key: string; fileName: string; contentType: string; length: number; createdAt: string }
const maxBytes = 10 * 1024 * 1024
async function listDocuments(): Promise<Document[]> {
  const response = await fetch('/api/documents')
  if (!response.ok) throw new Error('Could not list documents.')
  return response.json() as Promise<Document[]>
}

export default function DocumentsPanel() {
  const [documents, setDocuments] = useState<Document[]>([])
  const [selected, setSelected] = useState<File | null>(null)
  const [busy, setBusy] = useState(true)
  const [message, setMessage] = useState('Loading documents…')
  const [error, setError] = useState('')
  const [pendingDelete, setPendingDelete] = useState<string | null>(null)
  const input = useRef<HTMLInputElement>(null)

  useEffect(() => {
    let active = true
    listDocuments().then(data => {
      if (active) { setDocuments(data); setMessage('Local document store connected.') }
    }).catch(() => { if (active) { setMessage(''); setError('Could not load documents. Start the local API, then refresh.') } })
      .finally(() => { if (active) setBusy(false) })
    return () => { active = false }
  }, [])

  async function perform(action: () => Promise<void>) {
    setBusy(true); setError(''); setMessage('')
    try { await action() }
    catch (cause) { setError(`${cause instanceof Error ? cause.message : 'Request failed.'} Refresh to check the current document list.`) }
    finally { setBusy(false) }
  }

  function upload(event: FormEvent) {
    event.preventDefault()
    if (!selected) return
    if (selected.size > maxBytes) { setError('Choose a file of 10 MiB or less.'); return }
    void perform(async () => {
      const form = new FormData(); form.append('file', selected)
      const response = await fetch('/api/documents', { method: 'POST', body: form })
      if (!response.ok) throw new Error(response.status === 413 ? 'File exceeds the 10 MiB limit.' : `Upload failed (${response.status}). Check the filename and try again.`)
      setMessage(`Uploaded ${selected.name}.`)
      setSelected(null)
      if (input.current) input.current.value = ''
      setDocuments(await listDocuments())
    })
  }

  function download(document: Document) {
    void perform(async () => {
      const response = await fetch(`/api/documents/${document.key}`)
      if (!response.ok) throw new Error(`Download failed (${response.status}).`)
      const url = URL.createObjectURL(await response.blob())
      const link = window.document.createElement('a')
      link.href = url; link.download = document.fileName
      window.document.body.append(link); link.click(); link.remove()
      // Give the browser time to acquire the blob before releasing it.
      setTimeout(() => URL.revokeObjectURL(url), 1000)
      setMessage(`Download ready: ${document.fileName}.`)
    })
  }

  function remove(document: Document) {
    void perform(async () => {
      const response = await fetch(`/api/documents/${document.key}`, { method: 'DELETE' })
      if (!response.ok) throw new Error(`Delete failed (${response.status}).`)
      setPendingDelete(null); setMessage(`Deleted ${document.fileName}.`)
      setDocuments(await listDocuments())
    })
  }

  return <section id="documents" className={`container ${styles.panel}`} aria-labelledby="documents-title">
    <div className={styles.heading}><div><p className="eyebrow">Local document storage</p><h2 id="documents-title">Keep a file.</h2></div>
      <p>Files stay on this computer and survive API restarts. Up to 10 MiB per file; duplicate names are stored separately.</p></div>
    <form className={styles.upload} onSubmit={upload}>
      <label htmlFor="document-file">Choose a file<input ref={input} id="document-file" className="form-control" type="file" disabled={busy}
        onChange={event => { setSelected(event.target.files?.[0] ?? null); setError('') }} /></label>
      <button className="btn btn-dark" disabled={busy || !selected} type="submit">Upload file</button>
      <button className="btn btn-outline-dark" disabled={busy} type="button" onClick={() => void perform(async () => {
        setDocuments(await listDocuments()); setMessage('Documents refreshed.')
      })}>Refresh documents</button>
    </form>
    <p role="status" className={styles.status}>{busy ? 'Working…' : message}</p>
    {error && <p role="alert" className="alert alert-danger">{error}</p>}
    <div aria-busy={busy}>
      <p className={styles.count}>{documents.length} documents · newest first</p>
      {documents.length === 0 && !busy && !error && <p>No documents yet. Choose a file and upload it to begin.</p>}
      {documents.map(document => <article className={styles.document} key={document.key} aria-label={`Document ${document.fileName}`}>
        <div className={styles.details}><h3>{document.fileName}</h3>
          <p>{document.length.toLocaleString()} bytes · {document.contentType}<br /><time dateTime={document.createdAt}>{new Date(document.createdAt).toLocaleString()}</time></p>
          <p className={styles.key}>Object key: <code>{document.key}</code></p>
        </div>
        <div className={styles.actions}>
          <button className="btn btn-outline-dark" disabled={busy} onClick={() => download(document)}>Download</button>
          {pendingDelete === document.key ? <div className={styles.confirm}>
            <p>Delete this stored file?</p>
            <button className="btn btn-danger" disabled={busy} onClick={() => remove(document)}>Confirm delete</button>
            <button className="btn btn-outline-dark" disabled={busy} onClick={() => setPendingDelete(null)}>Cancel</button>
          </div> : <button className="btn btn-outline-danger" disabled={busy} onClick={() => setPendingDelete(document.key)}>Delete</button>}
        </div>
      </article>)}
    </div>
  </section>
}
