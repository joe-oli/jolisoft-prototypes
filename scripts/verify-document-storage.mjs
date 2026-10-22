import { spawn } from 'node:child_process'
import { createWriteStream } from 'node:fs'
import { mkdir, readFile } from 'node:fs/promises'
import { createRequire } from 'node:module'
import { fileURLToPath } from 'node:url'
import path from 'node:path'
import net from 'node:net'

const root = fileURLToPath(new URL('../', import.meta.url))
const require = createRequire(path.join(root, 'DynamicQuestions/package.json'))
const { chromium, expect } = require('@playwright/test')
const output = path.join(root, 'artifacts/verification/document-storage', new Date().toISOString().replaceAll(/[:.]/g, '-'))
await mkdir(output, { recursive: true })
const log = createWriteStream(path.join(output, 'stack.log'))
const children = []
let browser
async function freePort(port, host) {
  await new Promise((resolve, reject) => {
    const socket = net.connect({ port, host })
    socket.on('connect', () => { socket.destroy(); reject(new Error(`Port ${port} occupied; stop the existing stack first.`)) })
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
async function stop(child) {
  if (child && child.exitCode === null && child.signalCode === null) await new Promise(resolve => { child.once('exit', resolve); child.kill() })
}
async function ready(url, child) {
  for (let attempt = 0; attempt < 100; attempt++) {
    if (child.exitCode !== null) throw new Error('Server exited; inspect stack.log.')
    try { if ((await fetch(url)).ok) return } catch {}
    await new Promise(resolve => setTimeout(resolve, 200))
  }
  throw new Error(`Timed out waiting for ${url}`)
}
function startApi() {
  return start('dotnet', [path.join(root, 'Jolisoft.Demo.WebAPI/bin/Debug/net10.0/Jolisoft.Demo.WebAPI.dll'), '--urls', 'http://127.0.0.1:6041'], path.join(root, 'Jolisoft.Demo.WebAPI'))
}

try {
  for (const port of [6041, 6173]) for (const host of ['127.0.0.1', '::1']) await freePort(port, host)
  let api = startApi()
  const ui = start(process.execPath, [path.join(root, 'ShowcaseShell/node_modules/vite/bin/vite.js'), 'preview', '--host', '127.0.0.1', '--port', '6173', '--strictPort'], path.join(root, 'ShowcaseShell'))
  await Promise.all([ready('http://127.0.0.1:6041/api/documents', api), ready('http://127.0.0.1:6173', ui)])
  browser = await chromium.launch({ channel: 'msedge', headless: true })
  const page = await browser.newPage({ viewport: { width: 1440, height: 1000 }, acceptDownloads: true })
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await page.goto('http://127.0.0.1:6173')
  await page.getByRole('link', { name: 'Open local documents' }).click()
  const panel = page.getByRole('region', { name: 'Keep a file.' })
  await expect(panel.getByRole('status')).toHaveText('Local document store connected.')
  await expect(panel.getByRole('button', { name: 'Upload file' })).toBeDisabled()
  const fixture = { name: 'ACME-example.bin', mimeType: 'application/octet-stream', buffer: Buffer.from(Array.from({ length: 100000 }, (_, i) => i % 256)) }
  await panel.getByLabel('Choose a file').setInputFiles({ name: 'too-large.bin', mimeType: 'application/octet-stream', buffer: Buffer.alloc(10 * 1024 * 1024 + 1) })
  await panel.getByRole('button', { name: 'Upload file' }).click()
  await expect(panel.getByRole('alert')).toContainText('10 MiB or less')
  await panel.getByLabel('Choose a file').setInputFiles(fixture)
  await page.route('**/api/documents', route => route.request().method() === 'POST' ? route.fulfill({ status: 500, body: 'Simulated error' }) : route.continue())
  await panel.getByRole('button', { name: 'Upload file' }).click()
  await expect(panel.getByRole('alert')).toContainText('Upload failed (500)')
  await page.unroute('**/api/documents')
  await panel.getByRole('button', { name: 'Upload file' }).click()
  await expect(panel.getByRole('status')).toHaveText('Uploaded ACME-example.bin.')
  await expect(panel.getByRole('article')).toHaveCount(1)
  await panel.getByLabel('Choose a file').setInputFiles(fixture)
  await panel.getByRole('button', { name: 'Upload file' }).click()
  await expect(panel.getByRole('article')).toHaveCount(2)
  const before = await (await page.request.get('http://127.0.0.1:6173/api/documents')).json()
  if (new Set(before.map(item => item.key)).size !== 2) throw new Error('Duplicate-name objects share a key.')
  await stop(api)
  api = startApi()
  await ready('http://127.0.0.1:6041/api/documents', api)
  await page.reload()
  await expect(panel.getByRole('article')).toHaveCount(2)
  const after = await (await page.request.get('http://127.0.0.1:6173/api/documents')).json()
  if (JSON.stringify(before) !== JSON.stringify(after)) throw new Error('Metadata changed across API restart.')
  const downloadEvent = page.waitForEvent('download')
  await panel.getByRole('article').first().getByRole('button', { name: 'Download', exact: true }).click()
  const download = await downloadEvent
  if (download.suggestedFilename() !== fixture.name) throw new Error('Download filename differs.')
  const downloadedPath = path.join(output, 'downloaded.bin')
  await download.saveAs(downloadedPath)
  if (!(await readFile(downloadedPath)).equals(fixture.buffer)) throw new Error('Downloaded bytes differ after API restart.')
  await expect(panel.getByRole('status')).toHaveText('Download ready: ACME-example.bin.')
  await panel.screenshot({ path: path.join(output, 'desktop.png') })
  await page.setViewportSize({ width: 390, height: 844 })
  await panel.screenshot({ path: path.join(output, 'mobile.png') })
  if (!await panel.evaluate(element => element.scrollWidth <= element.clientWidth)) throw new Error('Mobile panel overflows.')
  const first = panel.getByRole('article').first()
  await first.getByRole('button', { name: 'Delete', exact: true }).click()
  await first.getByRole('button', { name: 'Cancel', exact: true }).click()
  await expect(panel.getByRole('article')).toHaveCount(2)
  await page.route('**/api/documents/*', route => route.request().method() === 'DELETE' ? route.fulfill({ status: 500, body: 'Simulated delete error' }) : route.continue())
  await first.getByRole('button', { name: 'Delete', exact: true }).click()
  await first.getByRole('button', { name: 'Confirm delete', exact: true }).click()
  await expect(panel.getByRole('alert')).toContainText('Delete failed (500)')
  await expect(panel.getByRole('article')).toHaveCount(2)
  await page.unroute('**/api/documents/*')
  await first.getByRole('button', { name: 'Confirm delete', exact: true }).click()
  await expect(panel.getByRole('article')).toHaveCount(1)
  await panel.getByRole('article').getByRole('button', { name: 'Delete', exact: true }).click()
  await panel.getByRole('article').getByRole('button', { name: 'Confirm delete', exact: true }).click()
  await expect(panel.getByRole('article')).toHaveCount(0)
  await page.route('**/api/documents', route => route.abort())
  await panel.getByRole('button', { name: 'Refresh documents' }).click()
  await expect(panel.getByRole('alert')).toBeVisible()
  await page.unroute('**/api/documents')
  await panel.getByRole('button', { name: 'Refresh documents' }).click()
  await expect(panel.getByRole('alert')).toHaveCount(0)
  await expect(panel.getByText('No documents yet. Choose a file and upload it to begin.')).toBeVisible()
  if (errors.length) throw new Error(errors.join('\n'))
  console.log(`PASS: browser upload/download/delete, duplicate names, byte integrity and metadata across API restart, errors/recovery, mobile layout. Evidence: ${output}`)
} finally {
  await browser?.close()
  for (const child of children.reverse()) await stop(child)
  log.end()
}
