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
const output = path.join(root, 'artifacts/verification/xml-workbench')
await mkdir(output, { recursive: true })
const log = createWriteStream(path.join(output, 'stack.log'))
const children = []
let browser
async function freePort(port, host) {
  await new Promise((resolve, reject) => {
    const socket = net.connect({ port, host })
    socket.on('connect', () => { socket.destroy(); reject(new Error(`Port ${port} occupied. Stop the existing stack first.`)) })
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
    if (child.exitCode !== null || child.signalCode !== null) throw new Error('Verification server exited; inspect stack.log.')
    try { if ((await fetch(url)).ok) return } catch {}
    await new Promise(resolve => setTimeout(resolve, 200))
  }
  throw new Error(`Timed out: ${url}`)
}

try {
  for (const port of [6041, 6173]) for (const host of ['127.0.0.1', '::1']) await freePort(port, host)
  const api = start('dotnet', [path.join(root, 'Jolisoft.Demo.WebAPI/bin/Debug/net10.0/Jolisoft.Demo.WebAPI.dll'), '--urls', 'http://127.0.0.1:6041'], path.join(root, 'Jolisoft.Demo.WebAPI'))
  const ui = start(process.execPath, [path.join(root, 'ShowcaseShell/node_modules/vite/bin/vite.js'), 'preview', '--host', '127.0.0.1', '--port', '6173', '--strictPort'], path.join(root, 'ShowcaseShell'))
  await Promise.all([ready('http://127.0.0.1:6041/api/serialization/xml/sample', api), ready('http://127.0.0.1:6173', ui)])
  browser = await chromium.launch({ channel: 'msedge', headless: true })
  const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } })
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await page.goto('http://127.0.0.1:6173')
  await page.getByRole('link', { name: 'Open XML workbench', exact: true }).click()
  const panel = page.getByRole('region', { name: 'There and back.' })
  const json = panel.getByLabel('JSON input', { exact: true })
  const xml = panel.getByLabel('XML input / normalized output', { exact: true })
  const convert = panel.getByRole('button', { name: 'JSON to XML to JSON', exact: true })
  const deserialize = panel.getByRole('button', { name: 'Deserialize XML', exact: true })
  await expect(convert).toBeDisabled()
  await panel.getByRole('button', { name: 'Load populated sample' }).click()
  await expect(convert).toBeEnabled()
  const sample = JSON.parse(await json.inputValue())
  sample.customer = 'ACME <Example> & café'
  await json.fill(JSON.stringify(sample, null, 2))
  await convert.click()
  await expect(panel.getByRole('status')).toContainText('Round trip complete.')
  const restored = panel.getByLabel('Restored JSON', { exact: true })
  if (JSON.parse(await restored.innerText()).customer !== sample.customer) throw new Error('Restored Unicode text differs.')
  const validXml = await xml.inputValue()
  if (!validXml.includes('&lt;Example&gt; &amp; café') || !validXml.includes('addr:Address')) throw new Error('Expected escaped text and namespace missing.')
  await panel.screenshot({ path: path.join(output, 'desktop.png') })
  const alternate = validXml.replaceAll('<acme:', '<other:').replaceAll('</acme:', '</other:').replace('xmlns:acme=', 'xmlns:other=')
  await xml.fill(alternate)
  await expect(panel.getByText('Inputs changed', { exact: true })).toBeVisible()
  await deserialize.click()
  await expect(panel.getByRole('status')).toContainText('XML deserialized and normalized.')
  for (const invalid of ['<broken', validXml.replace('urn:acme:exchange:v1', 'urn:acme:wrong'), '<!DOCTYPE Exchange>' + validXml,
    validXml.replace('</acme:Exchange>', '<Unexpected /></acme:Exchange>')]) {
    await xml.fill(invalid)
    await deserialize.click()
    await expect(panel.getByRole('alert')).toContainText('XML does not match')
    await expect(xml).toHaveValue(invalid)
    if (JSON.parse(await restored.innerText()).customer !== sample.customer) throw new Error('Error changed previous result.')
  }
  await json.fill('{')
  await convert.click()
  await expect(panel.getByRole('alert')).toContainText('JSON is invalid')
  await panel.getByRole('button', { name: 'Load null-value sample' }).click()
  await expect(panel.getByText('No conversion result yet.')).toBeVisible()
  await convert.click()
  await expect(panel.getByRole('status')).toContainText('Round trip complete.')
  const nullXml = await xml.inputValue()
  const nullPayload = JSON.parse(await restored.innerText())
  if ((nullXml.match(/xsi:nil="true"/g) ?? []).length !== 2 || nullXml.includes('<Note') || nullPayload.address !== null || nullPayload.amount !== null || nullPayload.note !== null) throw new Error('Null semantics differ.')
  const empty = JSON.parse(await json.inputValue()); empty.note = ''; empty.amount = 0
  await json.fill(JSON.stringify(empty))
  await convert.click()
  await expect(panel.getByRole('status')).toContainText('Round trip complete.')
  const emptyPayload = JSON.parse(await restored.innerText())
  if (emptyPayload.note !== '' || emptyPayload.amount !== 0) throw new Error('Empty/zero values lost.')
  await page.route('**/api/serialization/xml/roundtrip', route => route.abort())
  await convert.click()
  await expect(panel.getByRole('alert')).toBeVisible()
  await page.unroute('**/api/serialization/xml/roundtrip')
  await convert.click()
  await expect(panel.getByRole('alert')).toHaveCount(0)
  await expect(panel.getByRole('status')).toContainText('Round trip complete.')
  await page.setViewportSize({ width: 390, height: 844 })
  await panel.screenshot({ path: path.join(output, 'mobile.png') })
  if (!await panel.evaluate(element => element.scrollWidth <= element.clientWidth)) throw new Error('Mobile panel overflows.')
  if (errors.length) throw new Error(errors.join('\n'))
  console.log('PASS: XML production-browser samples, round trips, namespace prefixes, null/empty/zero values, rejected XML/JSON, retained results, API recovery and mobile layout.')
} finally {
  await browser?.close()
  for (const child of children.reverse()) {
    if (child.exitCode === null && child.signalCode === null) await new Promise(resolve => { child.once('exit', resolve); child.kill() })
  }
  log.end()
}
