// A headless Chrome driven over the DevTools protocol with Node's built-in WebSocket: no packages.
import {spawn} from 'node:child_process';
import {mkdtempSync, rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';

function client(ws){
  let next = 0;
  const pending = new Map(), listeners = [];
  ws.addEventListener('message', ev => {
    const msg = JSON.parse(ev.data);
    if(msg.id !== undefined){
      const p = pending.get(msg.id);
      pending.delete(msg.id);
      msg.error ? p.reject(new Error(`${p.method}: ${msg.error.message}`)) : p.resolve(msg.result);
      return;
    }
    listeners.filter(l => l.method === msg.method && l.sessionId === msg.sessionId).forEach(l => l.fn(msg.params));
  });
  const send = (method, params = {}, sessionId) => new Promise((resolve, reject) => {
    const id = ++next;
    pending.set(id, {resolve, reject, method});
    ws.send(JSON.stringify({id, method, params, sessionId}));
  });
  const session = sessionId => ({
    send: (method, params) => send(method, params, sessionId),
    on: (method, fn) => listeners.push({method, sessionId, fn}),
    once: method => new Promise(resolve => {
      const l = {method, sessionId, fn: p => { listeners.splice(listeners.indexOf(l), 1); resolve(p); }};
      listeners.push(l);
    }),
  });
  return {send, session};
}

function devtoolsUrl(proc){
  return new Promise((resolve, reject) => {
    let err = '';
    proc.stderr.on('data', d => {
      err += d;
      const m = err.match(/DevTools listening on (ws:\/\/\S+)/);
      if(m) resolve(m[1]);
    });
    proc.on('exit', code => reject(new Error(`chrome exited with ${code} before DevTools was up:\n${err.slice(-800)}`)));
  });
}

// Launches Chrome with a throwaway profile and returns one page session plus close().
export async function launch({chrome, width, height}){
  const profile = mkdtempSync(join(tmpdir(), 'skill-canvas-chrome-'));
  const proc = spawn(chrome, ['--headless=new', '--remote-debugging-port=0', `--user-data-dir=${profile}`,
    '--no-first-run', '--no-default-browser-check', '--disable-extensions', '--disable-background-networking',
    '--hide-scrollbars', '--mute-audio', `--window-size=${width},${height}`, 'about:blank'],
  {stdio: ['ignore', 'ignore', 'pipe']});
  const close = () => { proc.kill('SIGKILL'); rmSync(profile, {recursive: true, force: true}); };
  try {
    const ws = new WebSocket(await devtoolsUrl(proc));
    await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = () => reject(new Error('DevTools socket failed')); });
    const browser = client(ws);
    const {targetId} = await browser.send('Target.createTarget', {url: 'about:blank'});
    const {sessionId} = await browser.send('Target.attachToTarget', {targetId, flatten: true});
    return {page: browser.session(sessionId), close: () => { ws.close(); close(); }};
  } catch(e){ close(); throw e; }
}
