import { useState } from 'react'
import styles from './XmlWorkbench.module.css'

type Exchange = {
  reference: string; customer: string; address: { street: string; city: string } | null
  amount: number | null; note: string | null
}
type Result = { xml: string; payload: Exchange }

async function readResponse<T>(response: Response): Promise<T> {
  const body = await response.json() as T & { error?: string; title?: string }
  if (!response.ok) throw new Error(body.error ?? body.title ?? `API request failed (${response.status}).`)
  return body
}

export default function XmlWorkbench() {
  const [json, setJson] = useState('')
  const [xml, setXml] = useState('')
  const [restored, setRestored] = useState('')
  const [busy, setBusy] = useState(false)
  const [dirty, setDirty] = useState(false)
  const [message, setMessage] = useState('Load a sample to begin, or paste your ACME JSON or XML.')
  const [error, setError] = useState('')

  async function perform(action: () => Promise<void>) {
    setBusy(true); setError(''); setMessage('Working…')
    try { await action() }
    catch (cause) {
      setMessage('')
      setError(cause instanceof Error ? cause.message : 'Request failed. Check the local API on port 6041.')
    } finally { setBusy(false) }
  }

  function loadSample(nullValues: boolean) {
    void perform(async () => {
      const payload = await readResponse<Exchange>(await fetch('/api/serialization/xml/sample'))
      if (nullValues) { payload.address = null; payload.amount = null; payload.note = null }
      setJson(JSON.stringify(payload, null, 2)); setXml(''); setRestored(''); setDirty(false)
      setMessage(`${nullValues ? 'Null-value' : 'Populated'} sample loaded. Click JSON to XML to JSON.`)
    })
  }

  function convert(fromXml: boolean) {
    void perform(async () => {
      let payload: unknown
      if (fromXml) {
        if (!xml.trim() || xml.length > 65536) throw new Error('Supply XML containing at most 65,536 characters.')
        payload = { xml }
      } else {
        try { payload = JSON.parse(json) }
        catch { throw new Error('JSON is invalid. Correct the JSON editor and try again.') }
      }
      const result = await readResponse<Result>(await fetch(`/api/serialization/xml/${fromXml ? 'deserialize' : 'roundtrip'}`, {
        method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload),
      }))
      setXml(result.xml); setRestored(JSON.stringify(result.payload, null, 2)); setDirty(false)
      setMessage(fromXml ? 'XML deserialized and normalized. Restored JSON is shown below.' : 'Round trip complete. Generated XML and restored JSON are shown below.')
    })
  }

  return <section id="xml-workbench" className={`container ${styles.panel}`} aria-labelledby="xml-title">
    <div className={styles.heading}><div><p className="eyebrow">XML serialization</p><h2 id="xml-title">There and back.</h2></div>
      <p>Explore element order, namespace identity and null values with fictional ACME data. Nothing is saved.</p></div>
    <div className={styles.samples}>
      <button className="btn btn-outline-dark" disabled={busy} onClick={() => loadSample(false)}>Load populated sample</button>
      <button className="btn btn-outline-dark" disabled={busy} onClick={() => loadSample(true)}>Load null-value sample</button>
      <span>Loading a sample replaces both editors and clears the previous result.</span>
    </div>
    <div className={styles.editors}>
      <div><label htmlFor="xml-json-input">JSON input</label>
        <textarea id="xml-json-input" value={json} disabled={busy} spellCheck={false} placeholder="Load a sample or paste ACME JSON"
          onChange={event => { setJson(event.target.value); setDirty(true); setError(''); setMessage('Inputs changed. Run a conversion to update the result.') }} />
        <button className="btn btn-dark" disabled={busy || !json.trim()} onClick={() => convert(false)}>JSON to XML to JSON</button></div>
      <div><label htmlFor="xml-text-input">XML input / normalized output</label>
        <textarea id="xml-text-input" value={xml} disabled={busy} spellCheck={false} placeholder="Generate XML from JSON, or paste ACME XML"
          onChange={event => { setXml(event.target.value); setDirty(true); setError(''); setMessage('Inputs changed. Run a conversion to update the result.') }} />
        <button className="btn btn-dark" disabled={busy || !xml.trim()} onClick={() => convert(true)}>Deserialize XML</button></div>
    </div>
    <p role="status" className={styles.status}>{message}</p>
    {error && <p role="alert" className="alert alert-danger">{error} Editors and the last successful result are retained.</p>}
    <p className={styles.note}>Address and Amount use <code>xsi:nil</code> for null. A null Note is omitted; an empty Note stays empty. Namespace URIs matter, even when prefixes change. Unknown elements, wrong order and DTDs are rejected.</p>
    <div className={styles.result} aria-busy={busy}>
      <h3>Last successful restored JSON {restored && dirty && <span className="badge text-bg-warning">Inputs changed</span>}</h3>
      {restored ? <pre aria-label="Restored JSON">{restored}</pre> : <p>No conversion result yet.</p>}
    </div>
  </section>
}
