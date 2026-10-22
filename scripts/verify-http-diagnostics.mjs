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
const output = path.join(root, 'artifacts/verification/http-diagnostics')
await mkdir(output, { recursive: true })
const log = createWriteStream(path.join(output, 'browser-stack.log'))
const children = []
let browser

async function freePort(port, host) {
  await new Promise((resolve, reject) => {
    const socket = net.connect({ port, host })
    socket.on('connect', () => { socket.destroy(); reject(new Error(`Port ${port} is occupied. Stop the existing stack first.`)) })
    socket.on('error', error => error.code === 'ECONNREFUSED' ? resolve() : reject(error))
  })
}
function start(command, args, cwd) {
  const child = spawn(command, args, { cwd, windowsHide: true,
    env: { ...process.env, ConnectionStrings__DefaultConnection: '' }, stdio: ['ignore', 'pipe', 'pipe'] })
  children.push(child)
  child.stdout.pipe(log, { end: false }); child.stderr.pipe(log, { end: false })
  child.on('error', error => log.write(error.message))
  return child
}
async function ready(url, child) {
  for (let attempt = 0; attempt < 100; attempt++) {
    if (child.exitCode !== null) throw new Error('Verification server exited; inspect browser-stack.log.')
    try { if ((await fetch(url)).ok) return } catch {}
    await new Promise(resolve => setTimeout(resolve, 200))
  }
  throw new Error(`Timed out: ${url}`)
}

try {
  for (const port of [6041, 6173]) for (const host of ['127.0.0.1', '::1']) await freePort(port, host)
  const api = start('dotnet', [path.join(root, 'Jolisoft.Demo.WebAPI/bin/Debug/net10.0/Jolisoft.Demo.WebAPI.dll'), '--urls', 'http://127.0.0.1:6041'], path.join(root, 'Jolisoft.Demo.WebAPI'))
  const ui = start(process.execPath, [path.join(root, 'ShowcaseShell/node_modules/vite/bin/vite.js'), 'preview', '--host', '127.0.0.1', '--port', '6173', '--strictPort'], path.join(root, 'ShowcaseShell'))
  await Promise.all([ready('http://127.0.0.1:6041/api/diagnostics', api), ready('http://127.0.0.1:6173', ui)])
  browser = await chromium.launch({ channel: 'msedge', headless: true })
  const page = await browser.newPage({ viewport: { width: 1440, height: 1000 } })
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  await page.goto('http://127.0.0.1:6173')
  await page.getByRole('link', { name: 'Open local HTTP diagnostics' }).click()
  const panel = page.getByRole('region', { name: 'Follow a request.' })
  await expect(panel.getByRole('status')).toHaveText('Local collector connected.')
  await panel.getByRole('button', { name: 'Clear collector' }).click()
  await expect(panel.getByText('No captured requests. Make a sample request to begin.')).toBeVisible()

  await panel.getByRole('button', { name: 'Make sample request' }).click()
  await expect(panel.getByRole('status')).toHaveText('Echo verified: all 29 message characters returned intact.')
  await expect(panel.getByRole('article')).toHaveCount(1)
  await expect(panel.getByText('Complete', { exact: true })).toHaveCount(2)
  await panel.getByLabel('Sample size').selectOption('large')
  await panel.getByRole('button', { name: 'Make sample request' }).click()
  await expect(panel.getByRole('status')).toHaveText('Echo verified: all 13,000 message characters returned intact.')
  await expect(panel.getByText('Truncated at 4 KiB', { exact: true })).toHaveCount(2)
  await expect(panel.getByRole('article')).toHaveCount(2)
  await panel.getByText('Full echoed JSON', { exact: true }).click()
  const echoed = JSON.parse(await panel.locator('details pre').innerText())
  if (echoed.message !== 'Local diagnostics sample. '.repeat(500)) throw new Error('Full displayed echo differs from sample.')
  await panel.getByText('Full echoed JSON', { exact: true }).click()
  await panel.screenshot({ path: path.join(output, 'desktop.png') })

  await panel.getByRole('button', { name: 'Refresh entries' }).click()
  await expect(panel.getByRole('status')).toHaveText('Entries refreshed.')
  await expect(panel.getByRole('article')).toHaveCount(2)
  await page.request.get('http://127.0.0.1:6173/api/workflows')
  await panel.getByRole('button', { name: 'Refresh entries' }).click()
  await expect(panel.getByText('Omitted', { exact: true })).toHaveCount(2)
  await page.setViewportSize({ width: 390, height: 844 })
  await panel.screenshot({ path: path.join(output, 'mobile.png') })
  const fits = await panel.evaluate(element => element.scrollWidth <= element.clientWidth)
  if (!fits) throw new Error('Diagnostics panel overflows mobile width.')

  await page.route('**/api/diagnostics', route => route.abort())
  await panel.getByRole('button', { name: 'Refresh entries' }).click()
  await expect(panel.getByRole('alert')).toContainText('Displayed entries may be out of date.')
  await page.unroute('**/api/diagnostics')
  await panel.getByRole('button', { name: 'Refresh entries' }).click()
  await expect(panel.getByRole('alert')).toHaveCount(0)
  await panel.getByRole('button', { name: 'Clear collector' }).click()
  await expect(panel.getByRole('article')).toHaveCount(0)
  await panel.getByRole('button', { name: 'Refresh entries' }).click()
  await expect(panel.getByText('No captured requests. Make a sample request to begin.')).toBeVisible()
  if (errors.length) throw new Error(errors.join('\n'))
  console.log('PASS: production catalog sample/large echo, previews, omissions, refresh, clear, API-error recovery and mobile layout. Screenshots saved.')
} finally {
  await browser?.close()
  for (const child of children.reverse()) {
    if (child.exitCode === null) await new Promise(resolve => { child.once('exit', resolve); child.kill() })
  }
  log.end()
}
