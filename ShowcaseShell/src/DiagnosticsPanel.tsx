import { useEffect, useState } from 'react'
import styles from './DiagnosticsPanel.module.css'

type BodyPreview = { text: string | null; truncated: boolean; omissionReason: string | null }
type Entry = {
  correlationId: string; startedAt: string; method: string; path: string
  statusCode: number; durationMilliseconds: number; failed: boolean
  requestBody: BodyPreview; responseBody: BodyPreview
}

async function entriesFromApi(): Promise<Entry[]> {
  const response = await fetch('/api/diagnostics')
  if (!response.ok) throw new Error('Could not read diagnostics.')
  return response.json() as Promise<Entry[]>
}

function Preview({ label, body }: { label: string; body: BodyPreview }) {
  return <div className={styles.preview}>
    <h4>{label} <span className="badge text-bg-secondary">{body.omissionReason ? 'Omitted' : body.truncated ? 'Truncated at 4 KiB' : 'Complete'}</span></h4>
    {body.omissionReason ? <p>{body.omissionReason}</p> : <pre>{body.text || '(empty body)'}</pre>}
  </div>
}

export default function DiagnosticsPanel() {
  const [entries, setEntries] = useState<Entry[]>([])
  const [busy, setBusy] = useState(true)
  const [message, setMessage] = useState('Loading diagnostics…')
  const [error, setError] = useState('')
  const [large, setLarge] = useState(false)
  const [echo, setEcho] = useState('')

  useEffect(() => {
    let active = true
    entriesFromApi().then(data => {
      if (active) { setEntries(data); setMessage('Local collector connected.') }
    }).catch(() => {
      if (active) setError('Could not load diagnostics. Start the local API on port 6041, then refresh.')
    }).finally(() => { if (active) setBusy(false) })
    return () => { active = false }
  }, [])

  async function act(action: 'sample' | 'refresh' | 'clear') {
    setBusy(true)
    setError('')
    setMessage('Working…')
    try {
      let result = 'Entries refreshed.'
      if (action === 'sample') {
        const payload = { service: 'ACME', message: large ? 'Local diagnostics sample. '.repeat(500) : 'Hello from the local catalog.' }
        const response = await fetch('/api/diagnostics/echo', {
          method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload),
        })
        if (!response.ok) throw new Error(`Sample request failed (${response.status}).`)
        const received = await response.json() as typeof payload
        if (received.service !== payload.service || received.message !== payload.message) throw new Error('Echo did not match the complete sample.')
        setEcho(JSON.stringify(received, null, 2))
        result = `Echo verified: all ${payload.message.length.toLocaleString()} message characters returned intact.`
      } else if (action === 'clear') {
        const response = await fetch('/api/diagnostics', { method: 'DELETE' })
        if (!response.ok) throw new Error('Could not clear diagnostics.')
        setEcho('')
        result = 'Collector cleared.'
      }
      setEntries(await entriesFromApi())
      setMessage(result)
    } catch (cause) {
      setMessage('')
      setError(`${cause instanceof Error ? cause.message : 'Request failed.'} Check the local API and refresh. Displayed entries may be out of date.`)
    } finally { setBusy(false) }
  }

  return <section id="diagnostics" className={`container ${styles.panel}`} aria-labelledby="diagnostics-title">
    <div className={styles.heading}>
      <div><p className="eyebrow">Local HTTP diagnostics</p><h2 id="diagnostics-title">Follow a request.</h2></div>
      <p>Latest 20 requests. Body previews stop at 4 KiB. Restarting the API clears this local collector.</p>
    </div>
    <div className={styles.actions}>
      <label>Sample size
        <select className="form-select" value={large ? 'large' : 'small'} onChange={event => setLarge(event.target.value === 'large')} disabled={busy}>
          <option value="small">Small JSON</option><option value="large">Large JSON (over 4 KiB)</option>
        </select>
      </label>
      <button className="btn btn-dark" disabled={busy} onClick={() => void act('sample')}>Make sample request</button>
      <button className="btn btn-outline-dark" disabled={busy} onClick={() => void act('refresh')}>Refresh entries</button>
      <button className="btn btn-outline-dark" disabled={busy} onClick={() => void act('clear')}>Clear collector</button>
    </div>
    <p className={styles.status} role="status">{message}</p>
    {error && <p role="alert" className="alert alert-danger">{error}</p>}
    <p className={styles.note}>Only the fictional JSON echo endpoint captures bodies. Other requests show an omission reason. Headers and query strings are excluded. Refresh and clear do not create entries.</p>
    {echo && <details className={styles.echo}><summary>Full echoed JSON</summary><pre>{echo}</pre></details>}
    <div aria-busy={busy}>
      <p className={styles.count}>{entries.length} / 20 entries · newest first</p>
      {entries.length === 0 ? <p>No captured requests. Make a sample request to begin.</p> : [...entries].reverse().map(entry => <article className={styles.entry} key={`${entry.correlationId}-${entry.startedAt}`}>
        <div className={styles.entryHeading}><h3>{entry.method} {entry.path}</h3><span className={`badge ${entry.failed || entry.statusCode >= 400 ? 'text-bg-danger' : 'text-bg-success'}`}>{entry.statusCode}{entry.failed ? ' · Pipeline failed' : ''}</span></div>
        <p className={styles.metadata}><time dateTime={entry.startedAt}>{new Date(entry.startedAt).toLocaleString()}</time> · {entry.durationMilliseconds.toFixed(1)} ms<br />Correlation ID: <code>{entry.correlationId}</code></p>
        <div className={styles.previews}><Preview label="Request body" body={entry.requestBody} /><Preview label="Response body" body={entry.responseBody} /></div>
      </article>)}
    </div>
  </section>
}
