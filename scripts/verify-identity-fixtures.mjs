import { spawn } from 'node:child_process'
import { createWriteStream } from 'node:fs'
import { mkdir } from 'node:fs/promises'
import { createRequire } from 'node:module'
import { fileURLToPath } from 'node:url'
import path from 'node:path'
import net from 'node:net'

const root = fileURLToPath(new URL('../', import.meta.url))
const require = createRequire(path.join(root, 'DynamicQuestions/package.json'))
const { chromium, expect } = require('@playwright/test')
const output = path.join(root, 'artifacts/verification/identity-fixtures')
await mkdir(output, { recursive: true })
const log = createWriteStream(path.join(output, 'browser-stack.log'))
const children = []
let browser
async function freePort(port, host) {
  await new Promise((resolve, reject) => {
    const socket = net.connect({ port, host })
    socket.on('connect', () => { socket.destroy(); reject(new Error(`Port ${port} occupied; stop the local stack first.`)) })
    socket.on('error', error => error.code === 'ECONNREFUSED' ? resolve() : reject(error))
  })
}
function start(command, args, cwd) {
  const child = spawn(command, args, { cwd, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'],
    env: { ...process.env, ConnectionStrings__DefaultConnection: '', LocalObjectStorage__RootPath: path.join(output, 'objects') } })
  children.push(child)
  child.stdout.pipe(log, { end: false }); child.stderr.pipe(log, { end: false })
  child.on('error', error => log.write(error.message))
  return child
}
async function ready(url, child) {
  for (let i = 0; i < 100; i++) {
    if (child.exitCode !== null || child.signalCode !== null) throw new Error('Server exited; inspect browser-stack.log.')
    try { if ((await fetch(url)).ok) return } catch {}
    await new Promise(resolve => setTimeout(resolve, 200))
  }
  throw new Error(`Timed out: ${url}`)
}

try {
  for (const port of [6041, 6173]) for (const host of ['127.0.0.1', '::1']) await freePort(port, host)
  const api = start('dotnet', [path.join(root, 'Jolisoft.Demo.WebAPI/bin/Debug/net10.0/Jolisoft.Demo.WebAPI.dll'), '--urls', 'http://127.0.0.1:6041'], path.join(root, 'Jolisoft.Demo.WebAPI'))
  const ui = start(process.execPath, [path.join(root, 'ShowcaseShell/node_modules/vite/bin/vite.js'), 'preview', '--host', '127.0.0.1', '--port', '6173', '--strictPort'], path.join(root, 'ShowcaseShell'))
  await Promise.all([ready('http://127.0.0.1:6041/api/identity-fixtures', api), ready('http://127.0.0.1:6173', ui)])
  browser = await chromium.launch({ channel: 'msedge', headless: true })
  const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } })
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await page.goto('http://127.0.0.1:6173')
  await page.getByRole('link', { name: 'Open claims and policy demo', exact: true }).click()
  const panel = page.getByRole('region', { name: 'Profile to permission.' })
  await expect(panel.getByRole('status')).toHaveText('Choose a scenario and evaluate it.')
  const result = panel.getByRole('article', { name: 'Fixture evaluation result' })
  const scenarios = [
    ['anonymous', 401, 'Anonymous'], ['editor', 200, 'Allowed'], ['viewer', 403, 'Forbidden'],
    ['missing-given-name', 200, 'Allowed'], ['malformed-business', 400, 'Invalid profile'],
    ['missing-organisation', 400, 'Invalid profile'], ['inactive-organisation', 400, 'Invalid profile'],
  ]
  for (const [id, status, outcome] of scenarios) {
    await panel.getByLabel('Scenario', { exact: true }).selectOption(id)
    const responseEvent = page.waitForResponse(response => response.url().endsWith('/api/identity-fixtures/evaluate'))
    await panel.getByRole('button', { name: 'Evaluate scenario' }).click()
    const response = await responseEvent
    if (response.status() !== status) throw new Error(`${id}: unexpected HTTP status`)
    await expect(panel.getByRole('status')).toHaveText(`Scenario evaluated. HTTP ${status}; expected ${status}.`)
    await expect(result.getByText(`HTTP ${status} · ${outcome}`, { exact: true })).toBeVisible()
    await expect(panel.getByRole('alert')).toHaveCount(0)
    const profile = result.getByRole('region', { name: 'Profile resolution', exact: true })
    const authorization = result.getByRole('region', { name: 'Authorization', exact: true })
    const policyClaims = result.getByRole('region', { name: 'Derived policy claims', exact: true })
    if (id === 'viewer') {
      await expect(profile).toContainText('Riley Example')
      await expect(policyClaims).not.toContainText('acme:fixture:permission')
    }
    if (id === 'editor') {
      await expect(policyClaims).toContainText('acme:fixture:permission')
      await expect(policyClaims).toContainText('edit')
      await panel.screenshot({ path: path.join(output, 'desktop.png') })
    }
    if (id === 'missing-given-name') await expect(profile.getByText('Example', { exact: true })).toBeVisible()
    if (status === 400) await expect(authorization).toContainText('Not evaluated because profile resolution failed.')
  }
  await panel.getByLabel('Scenario', { exact: true }).selectOption('editor')
  await expect(result.getByText('This result is for the previous selection.', { exact: true })).toBeVisible()
  await page.route('**/api/identity-fixtures/evaluate', route => route.fulfill({ status: 500, contentType: 'application/json', body: '{}' }))
  await panel.getByRole('button', { name: 'Evaluate scenario' }).click()
  await expect(panel.getByRole('alert')).toContainText('Unexpected API response (500).')
  await expect(result).toContainText('Result: Inactive organisation')
  await page.unroute('**/api/identity-fixtures/evaluate')
  await panel.getByRole('button', { name: 'Evaluate scenario' }).click()
  await expect(panel.getByRole('alert')).toHaveCount(0)
  await expect(result).toContainText('HTTP 200 · Allowed')
  await page.route('**/api/identity-fixtures', route => route.abort())
  await panel.getByRole('button', { name: 'Reload scenarios' }).click()
  await expect(panel.getByRole('alert')).toBeVisible()
  await page.unroute('**/api/identity-fixtures')
  await panel.getByRole('button', { name: 'Reload scenarios' }).click()
  await expect(panel.getByRole('alert')).toHaveCount(0)
  await expect(panel.getByRole('status')).toContainText('Scenarios reloaded.')
  await page.setViewportSize({ width: 390, height: 844 })
  await panel.screenshot({ path: path.join(output, 'mobile.png') })
  if (!await panel.evaluate(element => element.scrollWidth <= element.clientWidth)) throw new Error('Mobile panel overflows.')
  if ((await page.context().cookies()).length !== 0) throw new Error('Fixture evaluation unexpectedly created a cookie.')
  const workflow = await page.request.get('http://127.0.0.1:6173/api/workflows')
  if (!workflow.ok()) throw new Error('Ordinary workflow access changed.')
  if (errors.length) throw new Error(errors.join('\n'))
  console.log('PASS: all seven browser scenarios/statuses, profile/policy distinction, permission display, prior selection/error retention, API recovery, no cookies, unchanged workflow access and mobile layout.')
} finally {
  await browser?.close()
  for (const child of children.reverse()) {
    if (child.exitCode === null && child.signalCode === null) await new Promise(resolve => { child.once('exit', resolve); child.kill() })
  }
  log.end()
}
