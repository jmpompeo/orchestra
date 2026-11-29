import { readFileSync } from 'node:fs';
import vm from 'node:vm';
import test from 'node:test';
import assert from 'node:assert/strict';

const html = readFileSync(new URL('../skills/prep/templates/dashboard.html', import.meta.url), 'utf8');
const code = [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)].at(-1)[1];
function api() { const context = vm.createContext({}); vm.runInContext(code, context); return context.OrchestraDashboard; }
const now = Date.parse('2026-11-29T12:00:00Z');
function state(overrides = {}) {
  return { version: 1, runId: 'Example run', events: [], staleAfterSeconds: 60,
    snapshot: { outcome: 'Deliver a usable preview', phase: 'progressing', current: 'Building preview', next: 'Validate preview', changes: ['Added preview'], tasks: [{id: 't1', name: 'Preview interaction', state: 'implemented', evidence: 'Preview created'}], action: null, implementation: 'in-progress', validation: 'pending', outcomeStatus: 'unverified', outcomeEvidence: 'User acceptance pending', source: 'orchestrator', updatedAt: '2026-11-29T11:59:30Z', ...overrides } };
}
class Element {
  constructor() { this.children = []; this.textContent = ''; this.hidden = false; this.attributes = {}; }
  set innerHTML(_) { throw new Error('Unsafe HTML rendering'); }
  appendChild(child) { this.children.push(child); return child; }
  replaceChildren() { this.children = []; }
  setAttribute(name, value) { this.attributes[name] = value; }
  removeAttribute(name) { delete this.attributes[name]; }
  addEventListener(name, handler) { this[name] = handler; }
  remove() { this.removed = true; }
}
function document() {
  const elements = new Map([...html.matchAll(/id="([^"]+)"/g)].map(([, id]) => [id, new Element()]));
  return { getElementById(id) { assert.ok(elements.has(id), `Unknown element ${id}`); return elements.get(id); }, createElement() { return new Element(); }, documentElement: new Element(), head: new Element() };
}
const scenarios = [
  ['pending', 'pending', 'pending', 'unverified', 'Pending'],
  ['progressing', 'in-progress', 'pending', 'unverified', 'In progress'],
  ['validating', 'complete', 'in-progress', 'unverified', 'Validating'],
  ['retrying', 'in-progress', 'failed', 'not-achieved', 'Retrying'],
  ['blocked', 'in-progress', 'pending', 'unverified', 'Blocked'],
  ['awaiting-input', 'complete', 'passed', 'unverified', 'Awaiting input'],
  ['resumed', 'in-progress', 'pending', 'unverified', 'Resumed'],
  ['completed', 'complete', 'passed', 'achieved', 'Completed'],
  ['completed', 'complete', 'passed', 'unverified', 'Completed']
];
for (const [phase, implementation, validation, outcomeStatus, expected] of scenarios) {
  test(`${phase}: implementation ${implementation}, validation ${validation}, outcome ${outcomeStatus}`, () => {
    const { derive, render } = api(), doc = document();
    const taskState = phase === 'completed' ? 'verified' : phase === 'pending' ? 'pending' : implementation === 'complete' ? 'implemented' : 'in-progress';
    const evidence = taskState === 'verified' ? 'Interaction checks passed' : 'Preview implementation underway';
    const outcomeEvidence = outcomeStatus === 'achieved' ? 'Preview acceptance checks passed' : outcomeStatus === 'not-achieved' ? 'Preview acceptance checks failed' : 'User acceptance pending';
    const action = ['blocked', 'awaiting-input'].includes(phase) ? { needed: 'Choose preview', blocks: 'Preview acceptance' } : null;
    const model = derive(state({ phase, implementation, validation, outcomeStatus, outcomeEvidence, action, tasks: [{ id: 't1', name: 'Preview interaction', state: taskState, evidence }] }), now);
    render(doc, model);
    assert.equal(doc.getElementById('phase').textContent, expected);
    assert.equal(model.outcomeStatus, outcomeStatus);
    assert.equal(doc.getElementById('outcome').textContent, outcomeStatus === 'not-achieved' ? 'Not achieved' : outcomeStatus[0].toUpperCase() + outcomeStatus.slice(1));
    assert.equal(doc.getElementById('tasks').children[0].textContent, 'Preview interaction · ' + (taskState === 'in-progress' ? 'In progress' : taskState[0].toUpperCase() + taskState.slice(1)) + ' — ' + evidence);
    assert.equal(doc.getElementById('action').hidden, action === null);
    assert.equal(doc.getElementById('evidence').textContent, outcomeEvidence);
  });
}
test('staleness follows report timestamp independently of recent hooks and usage', () => {
  const { derive, render } = api(), input = state(), doc = document();
  input.lastHookAt = new Date(now + 120000).toISOString(); input.hookState = 'active'; input.usageUpdatedAt = input.lastHookAt;
  const model = derive(input, now + 120000); render(doc, model);
  assert.equal(model.stale, true); assert.equal(model.age, 150);
  assert.equal(model.phase, 'progressing'); assert.match(doc.getElementById('freshness').textContent, /Stale — showing last known state/);
  assert.equal(model.updatedAt, input.snapshot.updatedAt);
  const fresh = derive(state({ updatedAt: new Date(now + 120000).toISOString() }), now + 120000);
  assert.equal(fresh.stale, false); assert.equal(fresh.age, 0);
});
test('prominent action states what is needed and what it blocks', () => {
  const { derive, render } = api(), doc = document();
  render(doc, derive(state({ phase: 'awaiting-input', action: { needed: 'Choose a preview', blocks: 'Release validation' } }), now));
  assert.equal(doc.getElementById('action').hidden, false);
  assert.equal(doc.getElementById('needed').textContent, 'Choose a preview');
  assert.equal(doc.getElementById('blocks').textContent, 'Blocks: Release validation');
  render(doc, derive(state(), now)); assert.equal(doc.getElementById('action').hidden, true);
});
test('legacy finished events establish neither verification nor outcome', () => {
  const { derive, render } = api(), doc = document(), input = state(); delete input.snapshot;
  input.totalTasks = 1; input.events = [{ task: 't1', status: 'finished', reason: 'Code written', at: '2026-11-29T11:59:30Z' }];
  const model = derive(input, now); render(doc, model);
  assert.equal(model.legacy, true); assert.equal(model.tasks[0].state, 'implemented');
  assert.equal(model.validation, 'unknown'); assert.equal(model.outcomeStatus, 'unverified'); assert.notEqual(model.phase, 'completed');
  assert.match(doc.getElementById('source').textContent, /Event-derived/);
});
for (const status of ['failed', 'blocked']) test(`legacy ${status} remains visible`, () => {
  const { derive, render } = api(), doc = document(), input = state(); delete input.snapshot;
  input.events = [{ task: 'preview', status, reason: 'Needs dependency', at: '2026-11-29T11:59:30Z' }];
  render(doc, derive(input, now));
  assert.equal(doc.getElementById('action').hidden, false);
  assert.match(doc.getElementById('needed').textContent, new RegExp(status + ' — Needs dependency'));
});
test('malicious data remains literal text across every data surface', () => {
  const { derive, render } = api(), doc = document(), attack = '<img src=x onerror="alert(1)">';
  const input = state({ outcome: attack, current: attack, next: attack, changes: [attack], source: attack, outcomeEvidence: attack, action: { needed: attack, blocks: attack }, tasks: [{ id: 'x', name: attack, state: 'verified', evidence: attack }] });
  input.events = [{ task: attack, status: 'started', reason: attack, at: '2026-11-29T11:59:30Z' }];
  render(doc, derive(input, now));
  for (const id of ['purpose', 'current', 'next', 'source', 'evidence', 'needed', 'blocks']) assert.ok(doc.getElementById(id).textContent.includes(attack));
  for (const id of ['changes', 'tasks', 'events']) assert.ok(doc.getElementById(id).children[0].textContent.includes(attack));
});
test('missing telemetry preserves explicit work and outcome', () => {
  const { derive, render } = api(), doc = document();
  const model = derive(state({ phase: 'completed', implementation: 'complete', validation: 'passed', outcomeStatus: 'achieved' }), now);
  render(doc, model); assert.equal(model.phase, 'completed'); assert.equal(model.outcomeStatus, 'achieved');
  assert.equal(doc.getElementById('telemetry').textContent, 'Native token telemetry unavailable.');
});
test('budget warnings are secondary and only prominent while work remains', () => {
  const { derive } = api(), input = state(); input.tokensUsed = 100; input.tokenBudget = 100;
  assert.match(derive(input, now).budgetWarning, /Token budget reached/);
  input.snapshot.phase = 'completed'; assert.equal(derive(input, now).budgetWarning, '');
});
test('refresh failure retains report and ages it; successful refresh uses reporter time', () => {
  const doc = document(); let interval, currentNow = now;
  class Clock extends Date { constructor(...args) { super(...(args.length ? args : [currentNow])); } static now() { return currentNow; } }
  const window = { ORCHESTRA_HEARTBEAT: state(), setInterval(callback) { interval = callback; } };
  const context = vm.createContext({ window, document: doc, Date: Clock }); vm.runInContext(code, context);
  const viewed = doc.getElementById('viewed').textContent;
  currentNow += 120000; interval(); let script = doc.head.children.at(-1); script.onerror();
  assert.match(doc.getElementById('freshness').textContent, /150s ago · Stale/);
  assert.match(doc.getElementById('error').textContent, /last known report/);
  assert.equal(doc.getElementById('phase').textContent, 'In progress');
  interval(); script = doc.head.children.at(-1); window.ORCHESTRA_HEARTBEAT = state({ phase: 'validating', updatedAt: new Date(currentNow).toISOString() }); script.onload();
  assert.equal(doc.getElementById('phase').textContent, 'Validating');
  assert.match(doc.getElementById('freshness').textContent, /0s ago · Fresh/);
  assert.equal(doc.getElementById('viewed').textContent, viewed);
  assert.equal(doc.getElementById('error').hidden, true);
});
test('themes work with unavailable file URL storage', () => {
  const { setupTheme } = api(), doc = document(); setupTheme(doc, () => { throw new Error('Unavailable'); });
  const theme = doc.getElementById('theme'); assert.equal(theme.value, 'system');
  theme.value = 'dark'; theme.change(); assert.equal(doc.documentElement.attributes['data-theme'], 'dark');
  theme.value = 'system'; theme.change(); assert.equal(doc.documentElement.attributes['data-theme'], undefined);
});
test('unsupported or missing heartbeat reports an actionable error', () => {
  for (const value of [null, {}, { version: 2, events: [] }]) assert.throws(() => api().derive(value), /Keep dashboard.html beside/);
});

test('newer blocked or failed events remain visible alongside the last explicit report', () => {
  const { derive, render } = api(), doc = document(), input = state({ phase: 'completed', implementation: 'complete', validation: 'passed' });
  input.events = [{ task: 'Preview interaction', status: 'failed', reason: 'Regression found', at: '2026-11-29T12:00:00Z' }];
  const model = derive(input, now); render(doc, model);
  assert.equal(model.phase, 'completed'); assert.equal(model.updatedAt, input.snapshot.updatedAt);
  assert.equal(doc.getElementById('event-warning').hidden, false);
  assert.match(doc.getElementById('event-warning').textContent, /failed — Regression found/);
  input.events.push({ task: 'Preview interaction', status: 'started', reason: 'Retry', at: '2026-11-29T12:00:01Z' });
  render(doc, derive(input, now)); assert.equal(doc.getElementById('event-warning').hidden, true);
});

test('wall-clock elapsed is pending before start, advances during work, and freezes at final report', () => {
  const { derive, render } = api(), doc = document(), input = state();
  render(doc, derive(input, now)); assert.match(doc.getElementById('elapsed').textContent, /Pending/);
  input.startedAt = '2026-11-29T11:00:00Z';
  render(doc, derive(input, now)); assert.match(doc.getElementById('elapsed').textContent, /1h 0m 0s/);
  assert.equal(derive(input, now + 60000).elapsed, 3660);
  input.snapshot.phase = 'completed'; input.snapshot.implementation = 'complete'; input.snapshot.validation = 'passed'; input.snapshot.tasks[0].state = 'verified';
  input.lastHookAt = '2026-11-29T13:00:00Z';
  const model = derive(input, now + 60000); render(doc, model);
  assert.equal(model.elapsed, 3570); assert.equal(derive(input, now + 600000).elapsed, 3570);
  assert.match(doc.getElementById('elapsed').textContent, /0h 59m 30s · Frozen at final report time/);
});
test('missing native hook sample is explicitly unavailable', () => {
  const { derive, render } = api(), doc = document(), input = state(); input.hookState = 'waiting';
  render(doc, derive(input, now)); assert.equal(doc.getElementById('hook').textContent, 'Native liveness unavailable; no hook sample');
});
test('newer event attention and event details use human task names when available', () => {
  const { derive, render } = api(), doc = document(), input = state();
  input.events = [{ task: 't1', status: 'blocked', reason: 'Dependency missing', at: '2026-11-29T12:00:00Z' }];
  render(doc, derive(input, now));
  assert.match(doc.getElementById('event-warning').textContent, /Preview interaction · blocked/);
  assert.match(doc.getElementById('events').children[0].textContent, /Preview interaction · blocked/);
  assert.equal(doc.getElementById('summary').textContent, 'Implementation in progress · Validation pending · Outcome unverified');
});

// Preserve main's compatible regressions while keeping event fallback explicitly limited.
test('zero native usage remains available and budgets wait for first task start', () => {
  const { derive, render } = api(), doc = document(), input = state();
  input.tokensUsed = 0; input.usageSource = 'cursor-sdk'; input.usageUpdatedAt = '2026-11-29T11:59:45Z';
  input.timeBudgetMinutes = 1;
  const model = derive(input, now); render(doc, model);
  assert.equal(model.elapsed, null); assert.equal(model.budgetWarning, '');
  assert.match(doc.getElementById('telemetry').textContent, /0 native tokens · cursor-sdk/);
  assert.match(doc.getElementById('elapsed').textContent, /Pending/);
});
test('legacy retry follows append order instead of timestamps or old completion', () => {
  const { derive } = api(), input = state(); delete input.snapshot;
  input.events = [
    {task:'a',status:'finished',reason:'Earlier finish',at:'2026-11-29T11:59:50Z'},
    {task:'a',status:'started',reason:'Retry',at:'2026-11-29T11:59:00Z'},
    {task:'b',status:'blocked',reason:'Decision needed',at:'2026-11-29T11:59:10Z'}
  ];
  const model = derive(input, now);
  assert.equal(model.tasks.find(t=>t.id==='a').state, 'in-progress');
  assert.match(model.action.needed, /Decision needed/);
  assert.equal(model.validation, 'unknown');
});
test('only active native hooks flag stale activity, independent of report freshness', () => {
  const { derive, render } = api(), doc = document(), input = state();
  input.lastHookAt = '2026-11-29T11:00:00Z';
  for (const hookState of ['waiting', 'stopped']) {
    input.hookState = hookState;
    assert.equal(derive(input, now).hookStale, false);
  }
  input.hookState = 'active';
  const model = derive(input, now); render(doc, model);
  assert.equal(model.hookStale, true); assert.equal(model.stale, false);
  assert.match(doc.getElementById('hook').textContent, /stale activity sample/);
});
test('all theme choices persist and local dashboard keeps safe script loading', () => {
  const { setupTheme } = api(), doc = document(), values = new Map([['orchestra-theme','dark']]);
  setupTheme(doc,()=>({getItem:key=>values.get(key),setItem:(key,value)=>values.set(key,value)}));
  const control = doc.getElementById('theme'); assert.equal(control.value,'dark');
  for (const choice of ['light','dark','system']) {
    control.value=choice;control.change();assert.equal(values.get('orchestra-theme'),choice);
    assert.equal(doc.documentElement.attributes['data-theme'],choice==='system'?undefined:choice);
  }
  assert.doesNotMatch(code,/innerHTML|fetch\(|XMLHttpRequest/);
  assert.match(html,/<script src="heartbeat.js"><\/script>/);
});
