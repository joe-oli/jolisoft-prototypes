import { useEffect, useState } from 'react'
import styles from './IdentityFixturesPanel.module.css'

type Scenario = { id: string; title: string; expectedStatus: number }
type Claim = { type: string; value: string }
type Evaluation = {
  scenario: string; mode: string; statusCode: number; outcome: string; stage: string
  policyEvaluated: boolean; policy: string; claims: Claim[]; policyClaims: Claim[]
  errorCode: string | null; explanation: string
  profile: null | {
    profile: { personId: string; displayName: string; givenName: string | null; email: string; organisationRegistration: string }
    organisation: { registration: string; name: string; active: boolean }
  }
}

async function loadScenarios(): Promise<Scenario[]> {
  const response = await fetch('/api/identity-fixtures')
  if (!response.ok) throw new Error('Could not load scenarios. Check the local API on port 6041.')
  return response.json() as Promise<Scenario[]>
}

function Claims({ label, claims }: { label: string; claims: Claim[] }) {
  function format(value: string) { try { return JSON.stringify(JSON.parse(value), null, 2) } catch { return value } }
  return <section className={styles.claims} aria-label={label}><h4>{label}</h4>
    {claims.length === 0 ? <p>No claims.</p> : <dl>{claims.map(claim => <div key={claim.type}>
      <dt>{claim.type}</dt><dd><pre>{format(claim.value)}</pre></dd>
    </div>)}</dl>}
  </section>
}

export default function IdentityFixturesPanel() {
  const [scenarios, setScenarios] = useState<Scenario[]>([])
  const [selected, setSelected] = useState('anonymous')
  const [result, setResult] = useState<Evaluation | null>(null)
  const [busy, setBusy] = useState(true)
  const [message, setMessage] = useState('Loading local scenarios…')
  const [error, setError] = useState('')

  useEffect(() => {
    let active = true
    loadScenarios().then(data => {
      if (active) { setScenarios(data); setMessage('Choose a scenario and evaluate it.') }
    }).catch(() => { if (active) { setMessage(''); setError('Could not load scenarios. Start the local API, then reload scenarios.') } })
      .finally(() => { if (active) setBusy(false) })
    return () => { active = false }
  }, [])

  async function perform(action: () => Promise<void>) {
    setBusy(true); setError(''); setMessage('Working…')
    try { await action() }
    catch (cause) {
      setMessage('')
      setError(`${cause instanceof Error ? cause.message : 'Request failed.'} Check the local API and retry. The previous result is retained.`)
    } finally { setBusy(false) }
  }

  function evaluate() {
    void perform(async () => {
      const response = await fetch('/api/identity-fixtures/evaluate', {
        method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ scenario: selected }),
      })
      // Expected 400/401/403 responses are scenario results, not transport errors.
      const body = await response.json() as Evaluation
      if (![200, 400, 401, 403].includes(response.status) || body.scenario !== selected ||
          body.statusCode !== response.status || body.mode !== 'Local fixture simulation')
        throw new Error(`Unexpected API response (${response.status}).`)
      setResult(body)
      const expected = scenarios.find(scenario => scenario.id === selected)?.expectedStatus
      setMessage(`Scenario evaluated. HTTP ${response.status}; expected ${expected}.`)
    })
  }

  const resultTitle = result && (scenarios.find(scenario => scenario.id === result.scenario)?.title ?? result.scenario)
  return <section id="identity-fixtures" className={`container ${styles.panel}`} aria-labelledby="identity-fixtures-title">
    <div className={styles.heading}><div><p className="eyebrow">Local fixture simulation</p><h2 id="identity-fixtures-title">Profile to permission.</h2></div>
      <p>Compare supplied claims, profile resolution and an edit policy. Evaluating a fixture does not sign you in or change access to the other demos.</p></div>
    <div className={styles.actions}>
      <div className={styles.selector}><label htmlFor="identity-scenario">Scenario</label><select id="identity-scenario" className="form-select" value={selected} disabled={busy || scenarios.length === 0}
        onChange={event => { setSelected(event.target.value); setError(''); setMessage('Selection changed. Evaluate to see its outcome.') }}>
        {scenarios.length === 0 && <option value="anonymous">Scenarios unavailable</option>}
        {scenarios.map(scenario => <option key={scenario.id} value={scenario.id}>{scenario.title} · expected {scenario.expectedStatus}</option>)}
      </select></div>
      <button className="btn btn-dark" disabled={busy || scenarios.length === 0} onClick={evaluate}>Evaluate scenario</button>
      <button className="btn btn-outline-dark" disabled={busy} onClick={() => void perform(async () => {
        setScenarios(await loadScenarios()); setMessage('Scenarios reloaded. Choose a scenario to evaluate.')
      })}>Reload scenarios</button>
    </div>
    <p className={styles.status} role="status">{message}</p>
    {error && <p className="alert alert-danger" role="alert">{error}</p>}
    {result ? <article className={styles.result} aria-label="Fixture evaluation result" aria-busy={busy}>
      <div className={styles.resultHeading}><h3>Result: {resultTitle}</h3>
        <span className={`badge ${result.statusCode === 200 ? 'text-bg-success' : result.statusCode === 400 ? 'text-bg-warning' : 'text-bg-dark'}`}>
          HTTP {result.statusCode} · {result.outcome}</span></div>
      {selected !== result.scenario && <p className={styles.previous}>This result is for the previous selection.</p>}
      <p>{result.explanation}</p>
      <div className={styles.stages}>
        <section aria-label="Profile resolution"><h4>1. Profile resolution</h4>
          {result.profile ? <dl className={styles.profile}>
            <dt>Name</dt><dd>{result.profile.profile.displayName}</dd>
            <dt>Person</dt><dd>{result.profile.profile.personId}</dd>
            <dt>Email</dt><dd>{result.profile.profile.email}</dd>
            <dt>Organisation</dt><dd>{result.profile.organisation.name} ({result.profile.organisation.registration})</dd>
          </dl> : <p>{result.statusCode === 401 ? 'No identity supplied; profile resolution skipped.' : 'Profile resolution failed.'}</p>}
          {result.errorCode && <p>Error code: <code>{result.errorCode}</code></p>}
        </section>
        <section aria-label="Authorization"><h4>2. Authorization</h4>
          <p>Policy: <code>{result.policy}</code></p>
          <p>{result.policyEvaluated ? `Evaluated: ${result.outcome}.` : 'Not evaluated because profile resolution failed.'}</p>
          <p className={styles.note}>Requires a fixture identity, edit permission, and matching person and active organisation.</p>
        </section>
      </div>
      <div className={styles.stages}><Claims label="Supplied profile claims" claims={result.claims} /><Claims label="Derived policy claims" claims={result.policyClaims} /></div>
    </article> : <p>No evaluation result yet.</p>}
  </section>
}
