using System.Text.Json;

namespace DIY.NDepend.Reporting;

public static class WebUiAssets
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string BuildSpaHtml(ReportPayload? payload, bool liveMode)
    {
        var json = payload is null
            ? "null"
            : JsonSerializer.Serialize(payload, JsonOptions).Replace("</", "<\\/", StringComparison.Ordinal);

        return HtmlTemplate
            .Replace("__LIVE_MODE__", liveMode ? "true" : "false", StringComparison.Ordinal)
            .Replace("__INITIAL_REPORT_JSON__", json, StringComparison.Ordinal);
    }

    private const string HtmlTemplate = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width, initial-scale=1.0" />
<title>DIY.NDepend — Static Analysis & Architecture Suite</title>
<style>
  :root {
    --bg: #0f172a;
    --bg-panel: #1e293b;
    --bg-card: #162032;
    --bg-hover: #263449;
    --border: #334155;
    --text: #e2e8f0;
    --muted: #94a3b8;
    --accent: #38bdf8;
    --accent-2: #818cf8;
    --pass: #16a34a;
    --warn: #d97706;
    --fail: #dc2626;
    --info: #0284c7;
    --font-mono: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
    --font-sans: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
  }
  * { box-sizing: border-box; }
  body { margin: 0; font-family: var(--font-sans); background: var(--bg); color: var(--text); font-size: 13px; line-height: 1.45; }
  header {
    display: flex; align-items: center; justify-content: space-between; gap: 12px;
    padding: 10px 18px; background: #0b1120; border-bottom: 1px solid var(--border);
    position: sticky; top: 0; z-index: 40;
  }
  .brand { display: flex; align-items: center; gap: 10px; font-weight: 700; font-size: 15px; letter-spacing: .3px; }
  .brand-badge { background: linear-gradient(135deg, #0284c7, #6366f1); color: #fff; padding: 3px 8px; border-radius: 5px; font-size: 11px; }
  .target-pill { font-family: var(--font-mono); font-size: 11px; color: var(--muted); background: var(--bg-panel); padding: 4px 10px; border-radius: 999px; border: 1px solid var(--border); max-width: 44vw; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .header-actions { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
  button, select, input, textarea {
    font-family: inherit; font-size: 12px; color: var(--text); background: var(--bg-panel);
    border: 1px solid var(--border); border-radius: 6px; padding: 6px 10px;
  }
  button { cursor: pointer; font-weight: 600; transition: background .15s, border-color .15s; }
  button:hover { background: var(--bg-hover); border-color: var(--accent); }
  button.primary { background: #0284c7; border-color: #0284c7; color: #fff; }
  button.primary:hover { background: #0369a1; }
  nav.tabs {
    display: flex; gap: 2px; padding: 0 18px; background: #0f172a; border-bottom: 1px solid var(--border);
    overflow-x: auto; position: sticky; top: 47px; z-index: 35;
  }
  nav.tabs button {
    border: none; border-bottom: 2px solid transparent; border-radius: 0; background: transparent;
    color: var(--muted); padding: 10px 13px; white-space: nowrap;
  }
  nav.tabs button:hover { color: var(--text); background: rgba(255,255,255,0.03); }
  nav.tabs button.active { color: var(--accent); border-bottom-color: var(--accent); }
  main { padding: 16px 18px 40px; max-width: 1680px; margin: 0 auto; }
  .grid { display: grid; gap: 14px; }
  .grid-4 { grid-template-columns: repeat(auto-fit, minmax(210px, 1fr)); }
  .grid-2 { grid-template-columns: repeat(auto-fit, minmax(420px, 1fr)); }
  .card {
    background: var(--bg-panel); border: 1px solid var(--border); border-radius: 10px; padding: 14px;
    box-shadow: 0 2px 8px rgba(0,0,0,.22);
  }
  .card h3 { margin: 0 0 10px; font-size: 13px; text-transform: uppercase; letter-spacing: .6px; color: var(--muted); display: flex; align-items: center; justify-content: space-between; }
  .kpi-val { font-size: 26px; font-weight: 700; line-height: 1.15; }
  .kpi-sub { font-size: 11px; color: var(--muted); margin-top: 4px; }
  .rating-badge {
    display: inline-flex; align-items: center; justify-content: center; width: 48px; height: 48px;
    border-radius: 10px; font-size: 26px; font-weight: 800; color: #fff;
  }
  .rating-A { background: #16a34a; } .rating-B { background: #65a30d; } .rating-C { background: #d97706; }
  .rating-D { background: #ea580c; } .rating-E { background: #dc2626; }
  .pill { display: inline-block; padding: 2px 8px; border-radius: 999px; font-size: 11px; font-weight: 700; }
  .pill-Pass { background: rgba(22,163,74,.2); color: #4ade80; border: 1px solid rgba(22,163,74,.5); }
  .pill-Warn { background: rgba(217,119,6,.2); color: #fbbf24; border: 1px solid rgba(217,119,6,.5); }
  .pill-Fail, .pill-Blocker, .pill-Critical { background: rgba(220,38,38,.22); color: #f87171; border: 1px solid rgba(220,38,38,.55); }
  .pill-High { background: rgba(234,88,12,.22); color: #fb923c; border: 1px solid rgba(234,88,12,.5); }
  .pill-Medium { background: rgba(217,119,6,.2); color: #fbbf24; border: 1px solid rgba(217,119,6,.45); }
  .pill-Low { background: rgba(56,189,248,.16); color: #7dd3fc; border: 1px solid rgba(56,189,248,.4); }
  .pill-New { background: rgba(239,68,68,.2); color: #fca5a5; }
  .pill-Existing { background: rgba(148,163,184,.16); color: #cbd5e1; }
  table { width: 100%; border-collapse: collapse; font-size: 12px; }
  th, td { padding: 7px 9px; border-bottom: 1px solid var(--border); text-align: left; }
  th { color: var(--muted); font-weight: 600; font-size: 11px; text-transform: uppercase; background: rgba(15,23,42,.45); position: sticky; top: 0; }
  tr:hover td { background: rgba(255,255,255,.03); }
  .num { text-align: right; font-variant-numeric: tabular-nums; }
  .mono { font-family: var(--font-mono); font-size: 11.5px; }
  .toolbar { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; margin-bottom: 12px; }
  .scroll-box { max-height: 540px; overflow: auto; border: 1px solid var(--border); border-radius: 8px; }
  .graph-stage { position: relative; height: 610px; background: #0b1120; border: 1px solid var(--border); border-radius: 8px; overflow: hidden; }
  .graph-drawer {
    position: absolute; right: 12px; top: 12px; width: 310px; max-height: 580px; overflow: auto;
    background: rgba(22,32,50,.96); border: 1px solid var(--border); border-radius: 8px; padding: 12px; display: none;
  }
  .dsm-wrap { overflow: auto; max-height: 620px; border: 1px solid var(--border); border-radius: 8px; background: #0b1120; }
  table.dsm th, table.dsm td { padding: 2px 5px; border: 1px solid #1e293b; text-align: center; font-size: 10.5px; white-space: nowrap; }
  table.dsm th.row-hdr { text-align: left; position: sticky; left: 0; background: #162032; z-index: 3; max-width: 240px; overflow: hidden; text-overflow: ellipsis; }
  table.dsm th.col-hdr { writing-mode: vertical-rl; transform: rotate(180deg); height: 130px; background: #162032; vertical-align: bottom; }
  td.dsm-diag { background: #334155; color: #e2e8f0; font-weight: 700; }
  td.dsm-uses { background: #15803d; color: #dcfce7; cursor: pointer; }
  td.dsm-usedby { background: #1d4ed8; color: #dbeafe; cursor: pointer; }
  td.dsm-cycle { background: #991b1b; color: #fecaca; font-weight: 700; cursor: pointer; }
  .treemap-stage { position: relative; width: 100%; height: 560px; background: #0b1120; border: 1px solid var(--border); border-radius: 8px; overflow: hidden; }
  .tm-node { position: absolute; border: 1px solid #0f172a; overflow: hidden; padding: 4px 5px; cursor: pointer; transition: filter .12s; }
  .tm-node:hover { filter: brightness(1.18); z-index: 5; outline: 1px solid #fff; }
  .tm-label { font-size: 11px; font-weight: 600; color: #fff; text-shadow: 0 1px 2px rgba(0,0,0,.85); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .tm-sub { font-size: 10px; color: rgba(255,255,255,.85); text-shadow: 0 1px 2px rgba(0,0,0,.85); }
  .bar-row { display: grid; grid-template-columns: 180px 1fr 70px; align-items: center; gap: 8px; margin-bottom: 6px; }
  .bar-track { height: 10px; background: #0f172a; border-radius: 999px; overflow: hidden; }
  .bar-fill { height: 100%; border-radius: 999px; background: linear-gradient(90deg, #0284c7, #38bdf8); }
  .rule-item { border: 1px solid var(--border); border-radius: 8px; padding: 10px 12px; margin-bottom: 8px; background: var(--bg-card); }
  .rule-head { display: flex; justify-content: space-between; align-items: center; gap: 8px; cursor: pointer; }
  .rule-body { margin-top: 10px; padding-top: 10px; border-top: 1px solid var(--border); display: none; }
  pre.code-box { background: #0b1120; border: 1px solid var(--border); border-radius: 6px; padding: 10px; overflow: auto; font-family: var(--font-mono); font-size: 11.5px; color: #bae6fd; white-space: pre-wrap; }
  .tooltip {
    position: fixed; pointer-events: none; background: rgba(11,17,32,.96); border: 1px solid var(--accent);
    border-radius: 6px; padding: 7px 10px; font-size: 11.5px; z-index: 100; display: none; max-width: 320px;
  }
  .modal-backdrop {
    position: fixed; inset: 0; background: rgba(0,0,0,.68); display: none; align-items: center; justify-content: center; z-index: 90;
  }
  .modal { background: var(--bg-panel); border: 1px solid var(--border); border-radius: 10px; width: min(860px, 94vw); max-height: 86vh; display: flex; flex-direction: column; overflow: hidden; }
  .modal-head { display: flex; justify-content: space-between; align-items: center; padding: 12px 16px; background: #0b1120; border-bottom: 1px solid var(--border); font-weight: 700; }
  .modal-body { padding: 16px; overflow: auto; }
  .banner { padding: 10px 14px; border-radius: 8px; margin-bottom: 14px; border: 1px solid var(--border); background: rgba(2,132,199,.12); display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 8px; }
  .hidden { display: none !important; }
</style>
</head>
<body>
<header>
  <div class="brand">
    <span class="brand-badge">DIY.NDepend</span>
    <span id="hdrTargetName">Static Analysis Suite</span>
    <span id="hdrSdk" class="target-pill"></span>
  </div>
  <div class="header-actions" id="liveActions"></div>
</header>
<nav class="tabs" id="navTabs"></nav>
<main id="appMain"></main>
<div id="tooltip" class="tooltip"></div>
<div id="modalBackdrop" class="modal-backdrop">
  <div class="modal">
    <div class="modal-head">
      <span id="modalTitle">Details</span>
      <button onclick="closeModal()">Close</button>
    </div>
    <div class="modal-body" id="modalBody"></div>
  </div>
</div>

<script>
const LIVE_MODE = __LIVE_MODE__;
let REPORT = __INITIAL_REPORT_JSON__;
let ACTIVE_TAB = 'dashboard';
let GRAPH_STATE = { scope: 'assemblies', includeThirdParty: false, zoom: 1, panX: 20, panY: 20 };
let DSM_STATE = { scope: 'assemblies' };
let TREEMAP_STATE = { areaMetric: 'loc', colorMetric: 'issuesCount', stack: [] };
let RULES_FILTER = { search: '', category: 'ALL', violatedOnly: true };
let ISSUES_FILTER = { search: '', severity: 'ALL', diff: 'ALL' };
let EXPLORER_STATE = { kind: 'types', search: '' };
let QUERY_TEMPLATES = [];

const TABS = [
  { id: 'dashboard', label: 'Dashboard' },
  { id: 'graph', label: 'Dependency Graph' },
  { id: 'dsm', label: 'Dependency Matrix' },
  { id: 'treemap', label: 'Treemap' },
  { id: 'avsi', label: 'Abstractness vs Instability' },
  { id: 'gates', label: 'Quality Gates & Debt' },
  { id: 'rules', label: 'Rules & Issues' },
  { id: 'explorer', label: 'Code Explorer' },
  { id: 'trends', label: 'Trends' },
  ...(LIVE_MODE ? [{ id: 'cqlinq', label: 'CQLinq Query Editor' }] : [])
];

function esc(v) {
  if (v === null || v === undefined) return '';
  return String(v).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
}

function showTooltip(evt, html) {
  const tt = document.getElementById('tooltip');
  tt.innerHTML = html;
  tt.style.display = 'block';
  tt.style.left = Math.min(window.innerWidth - 330, evt.clientX + 14) + 'px';
  tt.style.top = Math.min(window.innerHeight - 140, evt.clientY + 14) + 'px';
}
function hideTooltip() { document.getElementById('tooltip').style.display = 'none'; }
function openModal(title, html) {
  document.getElementById('modalTitle').textContent = title;
  document.getElementById('modalBody').innerHTML = html;
  document.getElementById('modalBackdrop').style.display = 'flex';
}
function closeModal() { document.getElementById('modalBackdrop').style.display = 'none'; }

async function initApp() {
  renderHeaderActions();
  renderTabs();
  if (LIVE_MODE && !REPORT) {
    try {
      const r = await fetch('/api/report');
      if (r.ok) REPORT = await r.json();
    } catch {}
  }
  if (LIVE_MODE) {
    try {
      const tr = await fetch('/api/query/templates');
      if (tr.ok) QUERY_TEMPLATES = await tr.json();
    } catch {}
  }
  renderActiveTab();
}

function renderHeaderActions() {
  const el = document.getElementById('liveActions');
  if (!REPORT) {
    document.getElementById('hdrTargetName').textContent = 'No target loaded';
    document.getElementById('hdrSdk').textContent = '';
  } else {
    document.getElementById('hdrTargetName').textContent = REPORT.summary.targetName;
    document.getElementById('hdrSdk').textContent = `.NET SDK ${REPORT.summary.sdkVersion} • ${REPORT.summary.analyzedAt}`;
  }
  if (!LIVE_MODE) {
    el.innerHTML = `<span class="pill pill-Existing">Standalone Report</span>`;
    return;
  }
  el.innerHTML = `
    <button class="primary" onclick="openAnalyzeModal()">Analyze Target...</button>
    <button onclick="saveBaseline()">Save Baseline</button>
    <button onclick="window.open('/api/export/html','_blank')">Export HTML</button>
    <button onclick="window.open('/api/export/sarif','_blank')">Export SARIF</button>
  `;
}

function renderTabs() {
  const nav = document.getElementById('navTabs');
  nav.innerHTML = TABS.map(t => `<button class="${t.id === ACTIVE_TAB ? 'active' : ''}" onclick="switchTab('${t.id}')">${esc(t.label)}</button>`).join('');
}

function switchTab(id) {
  ACTIVE_TAB = id;
  renderTabs();
  renderActiveTab();
}

function renderActiveTab() {
  const main = document.getElementById('appMain');
  if (!REPORT && ACTIVE_TAB !== 'cqlinq') {
    main.innerHTML = `<div class="card"><h3>Welcome to Visual DIY.NDepend</h3><p>Click <b>Analyze Target...</b> in the top bar to analyze any modern .NET <code>.sln</code>, <code>.slnx</code>, <code>.csproj</code>, <code>.ndproj</code>, or <code>.dll</code>.</p></div>`;
    return;
  }
  switch (ACTIVE_TAB) {
    case 'dashboard': renderDashboard(main); break;
    case 'graph': renderGraphTab(main); break;
    case 'dsm': renderDsmTab(main); break;
    case 'treemap': renderTreemapTab(main); break;
    case 'avsi': renderAvsITab(main); break;
    case 'gates': renderGatesTab(main); break;
    case 'rules': renderRulesTab(main); break;
    case 'explorer': renderExplorerTab(main); break;
    case 'trends': renderTrendsTab(main); break;
    case 'cqlinq': renderCqlinqTab(main); break;
  }
}

function renderDashboard(main) {
  const s = REPORT.summary, d = REPORT.debt, diff = REPORT.diff;
  const maxSev = Math.max(1, ...Object.values(d.issuesBySeverity));
  const sevOrder = ['Blocker','Critical','High','Medium','Low'];
  const sevColors = { Blocker:'#dc2626', Critical:'#ef4444', High:'#f97316', Medium:'#f59e0b', Low:'#38bdf8' };

  const diffBanner = diff ? `
    <div class="banner">
      <div><strong>Baseline Comparison</strong> (${esc(diff.baselineCreatedAt)}): Rating <b>${esc(diff.baselineRating)}</b> → <b>${esc(d.rating)}</b></div>
      <div>
        <span class="pill pill-Fail">+${diff.addedIssuesCount} Added</span>
        <span class="pill pill-Pass">-${diff.fixedIssuesCount} Fixed</span>
        <span class="pill pill-Existing">Debt Delta: ${esc(diff.formattedDebtDelta)}</span>
      </div>
    </div>` : '';

  const appAsms = REPORT.assemblies.filter(a => !a.isThirdParty);

  main.innerHTML = `
    ${diffBanner}
    <div class="grid grid-4" style="margin-bottom:14px;">
      <div class="card" style="display:flex;align-items:center;gap:14px;">
        <div class="rating-badge rating-${esc(d.rating)}">${esc(d.rating)}</div>
        <div>
          <div style="font-size:11px;color:var(--muted);text-transform:uppercase;">Technical Debt</div>
          <div class="kpi-val">${esc(d.formattedDebt)}</div>
          <div class="kpi-sub">${d.ratioPercent}% debt ratio • Est. ${esc(d.currency)} ${d.estimatedCost}</div>
        </div>
      </div>
      <div class="card">
        <h3>Codebase Size</h3>
        <div class="kpi-val">${s.totalLinesOfCode.toLocaleString()} <span style="font-size:13px;color:var(--muted);">LOC</span></div>
        <div class="kpi-sub">${s.assembliesCount} app assemblies • ${s.typesCount} types • ${s.methodsCount} methods • ${s.percentageComment}% comments</div>
      </div>
      <div class="card">
        <h3>Rules &amp; Issues</h3>
        <div class="kpi-val">${d.totalActiveIssues} <span style="font-size:13px;color:var(--muted);">active</span></div>
        <div class="kpi-sub">${d.rulesViolated} rules violated (${d.criticalRulesViolated} critical) • Annual Interest: ${esc(d.formattedAnnualInterest)}</div>
      </div>
      <div class="card">
        <h3>Architecture &amp; Coverage</h3>
        <div class="kpi-val">${s.coverageDataAvailable ? s.percentageCoverage + '% cov' : 'Avg CC ' + s.avgCyclomaticComplexity}</div>
        <div class="kpi-sub">Cycles: ${s.assemblyCyclesCount} asm • ${s.namespaceCyclesCount} ns • ${s.typeCyclesCount} types</div>
      </div>
    </div>

    <div class="grid grid-2" style="margin-bottom:14px;">
      <div class="card">
        <h3>Quality Gates</h3>
        <table>
          <thead><tr><th>Gate</th><th>Status</th><th class="num">Value</th><th class="num">Fail Threshold</th></tr></thead>
          <tbody>
            ${REPORT.qualityGates.map(q => `<tr>
              <td>${esc(q.name)}</td>
              <td><span class="pill pill-${esc(q.status)}">${esc(q.status)}</span></td>
              <td class="num mono">${esc(q.valueString)}</td>
              <td class="num mono">${q.failThreshold !== null ? esc(q.failThreshold + ' ' + q.unit) : '—'}</td>
            </tr>`).join('')}
          </tbody>
        </table>
      </div>
      <div class="card">
        <h3>Issues by Severity</h3>
        <div style="margin-top:8px;">
          ${sevOrder.map(sv => {
            const cnt = d.issuesBySeverity[sv] || 0;
            const pct = Math.round((cnt / maxSev) * 100);
            return `<div class="bar-row">
              <span><span class="pill pill-${sv}">${sv}</span></span>
              <div class="bar-track"><div class="bar-fill" style="width:${pct}%;background:${sevColors[sv]}"></div></div>
              <span class="num mono">${cnt}</span>
            </div>`;
          }).join('')}
        </div>
        <h3 style="margin-top:18px;">Assembly Build Order (Topological)</h3>
        <div style="display:flex;flex-wrap:wrap;gap:6px;">
          ${REPORT.buildOrder.length > 0
            ? REPORT.buildOrder.map((b, i) => `<span class="pill pill-Existing">${i + 1}. ${esc(b)}</span>`).join('')
            : `<span class="pill pill-Fail">Build order blocked by assembly dependency cycle</span>`}
        </div>
      </div>
    </div>

    <div class="card">
      <h3>Application Assemblies (${appAsms.length})</h3>
      <div class="scroll-box">
        <table>
          <thead><tr>
            <th>Assembly</th><th>TFM</th><th>PDB</th><th class="num">LOC</th><th class="num">Types</th><th class="num">Methods</th>
            <th class="num">Cov %</th><th class="num">A</th><th class="num">I</th><th class="num">Dn</th><th class="num">Cohesion</th><th>NS Cycle</th>
          </tr></thead>
          <tbody>
            ${appAsms.map(a => `<tr>
              <td class="mono">${esc(a.name)}</td>
              <td class="mono">${esc(a.targetFramework || '—')}</td>
              <td>${a.pdbFound ? 'Yes' : 'No'}</td>
              <td class="num">${a.nbLinesOfCode}</td>
              <td class="num">${a.nbTypes}</td>
              <td class="num">${a.nbMethods}</td>
              <td class="num">${s.coverageDataAvailable ? a.percentageCoverage + '%' : '—'}</td>
              <td class="num">${a.abstractness.toFixed(2)}</td>
              <td class="num">${a.instability.toFixed(2)}</td>
              <td class="num">${a.normDistFromMainSeq.toFixed(2)}</td>
              <td class="num">${a.relationalCohesion.toFixed(2)}</td>
              <td>${a.containsNamespaceCycle ? '<span class="pill pill-Fail">Cycle</span>' : '<span class="pill pill-Pass">OK</span>'}</td>
            </tr>`).join('')}
          </tbody>
        </table>
      </div>
    </div>
  `;
}

function renderGraphTab(main) {
  main.innerHTML = `
    <div class="card">
      <div class="toolbar">
        <label>Granularity:
          <select onchange="GRAPH_STATE.scope=this.value; drawDependencyGraph()">
            <option value="assemblies" ${GRAPH_STATE.scope==='assemblies'?'selected':''}>Assemblies</option>
            <option value="namespaces" ${GRAPH_STATE.scope==='namespaces'?'selected':''}>Namespaces</option>
            <option value="types" ${GRAPH_STATE.scope==='types'?'selected':''}>Types (Top 120)</option>
          </select>
        </label>
        <label><input type="checkbox" ${GRAPH_STATE.includeThirdParty?'checked':''} onchange="GRAPH_STATE.includeThirdParty=this.checked; drawDependencyGraph()" /> Include Third-Party</label>
        <button onclick="GRAPH_STATE.zoom*=1.2; applyGraphTransform()">Zoom +</button>
        <button onclick="GRAPH_STATE.zoom/=1.2; applyGraphTransform()">Zoom -</button>
        <button onclick="GRAPH_STATE.zoom=1; GRAPH_STATE.panX=20; GRAPH_STATE.panY=20; applyGraphTransform()">Reset View</button>
        <button onclick="exportGraphSvg()">Export SVG</button>
        <span class="kpi-sub">Drag background to pan • Scroll to zoom • Click a node to inspect dependencies</span>
      </div>
      <div class="graph-stage" id="graphStage">
        <svg id="graphSvg" width="100%" height="100%"></svg>
        <div id="graphDrawer" class="graph-drawer"></div>
      </div>
    </div>
  `;
  drawDependencyGraph();
}

function drawDependencyGraph() {
  const raw = REPORT.graphs[GRAPH_STATE.scope];
  const nodes = GRAPH_STATE.scope === 'assemblies' && !GRAPH_STATE.includeThirdParty
    ? raw.nodes.filter(n => !n.isThirdParty)
    : raw.nodes;
  const nodeIds = new Set(nodes.map(n => n.id));
  const edges = raw.edges.filter(e => nodeIds.has(e.from) && nodeIds.has(e.to));

  // Group nodes by topological Level
  const levelsMap = new Map();
  for (const n of nodes) {
    const lvl = n.level || 0;
    if (!levelsMap.has(lvl)) levelsMap.set(lvl, []);
    levelsMap.get(lvl).push(n);
  }
  const sortedLevels = [...levelsMap.keys()].sort((a, b) => b - a); // higher callers on left/top
  const pos = new Map();
  const colWidth = 230, rowHeight = 62;

  sortedLevels.forEach((lvl, colIdx) => {
    const list = levelsMap.get(lvl);
    list.sort((a, b) => b.loc - a.loc);
    list.forEach((n, rowIdx) => {
      const w = Math.min(200, Math.max(120, n.label.length * 7.2 + 24));
      const h = 36;
      pos.set(n.id, { x: colIdx * colWidth + 30, y: rowIdx * rowHeight + 30, w, h, node: n });
    });
  });

  const svg = document.getElementById('graphSvg');
  let edgeSvg = '';
  for (const e of edges) {
    const a = pos.get(e.from), b = pos.get(e.to);
    if (!a || !b) continue;
    const x1 = a.x + a.w, y1 = a.y + a.h / 2;
    const x2 = b.x, y2 = b.y + b.h / 2;
    const cx = (x1 + x2) / 2;
    const stroke = e.isCycleEdge ? '#ef4444' : '#475569';
    const sw = e.isCycleEdge ? 2.2 : 1.3;
    edgeSvg += `<path d="M${x1},${y1} C${cx},${y1} ${cx},${y2} ${x2},${y2}" fill="none" stroke="${stroke}" stroke-width="${sw}" marker-end="url(#${e.isCycleEdge?'arrowRed':'arrow'})" opacity="0.85" />`;
  }

  let nodeSvg = '';
  for (const p of pos.values()) {
    const n = p.node;
    const fill = n.inCycle ? '#7f1d1d' : n.isThirdParty ? '#78350f' : '#1e3a5f';
    const stroke = n.inCycle ? '#ef4444' : n.isThirdParty ? '#f59e0b' : '#38bdf8';
    const shortLabel = n.label.length > 26 ? n.label.slice(0, 24) + '..' : n.label;
    nodeSvg += `<g style="cursor:pointer" onclick="inspectGraphNode('${esc(n.id)}')">
      <rect x="${p.x}" y="${p.y}" width="${p.w}" height="${p.h}" rx="6" fill="${fill}" stroke="${stroke}" stroke-width="1.5" />
      <text x="${p.x + p.w/2}" y="${p.y + 16}" text-anchor="middle" fill="#f8fafc" font-size="11" font-weight="600">${esc(shortLabel)}</text>
      <text x="${p.x + p.w/2}" y="${p.y + 29}" text-anchor="middle" fill="#cbd5e1" font-size="9.5">LOC ${n.loc} • Ca ${n.ca} / Ce ${n.ce}</text>
    </g>`;
  }

  svg.innerHTML = `
    <defs>
      <marker id="arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="6" markerHeight="6" orient="auto"><path d="M 0 1 L 10 5 L 0 9 z" fill="#64748b" /></marker>
      <marker id="arrowRed" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto"><path d="M 0 1 L 10 5 L 0 9 z" fill="#ef4444" /></marker>
    </defs>
    <g id="graphViewport">${edgeSvg}${nodeSvg}</g>
  `;
  applyGraphTransform();

  const stage = document.getElementById('graphStage');
  let dragging = false, sx = 0, sy = 0;
  stage.onmousedown = e => { if (e.target === svg || e.target.id === 'graphStage') { dragging = true; sx = e.clientX; sy = e.clientY; } };
  window.onmousemove = e => { if (!dragging) return; GRAPH_STATE.panX += e.clientX - sx; GRAPH_STATE.panY += e.clientY - sy; sx = e.clientX; sy = e.clientY; applyGraphTransform(); };
  window.onmouseup = () => { dragging = false; };
  stage.onwheel = e => { e.preventDefault(); GRAPH_STATE.zoom = Math.max(0.2, Math.min(3, GRAPH_STATE.zoom * (e.deltaY < 0 ? 1.1 : 0.9))); applyGraphTransform(); };
}

function applyGraphTransform() {
  const vp = document.getElementById('graphViewport');
  if (vp) vp.setAttribute('transform', `translate(${GRAPH_STATE.panX},${GRAPH_STATE.panY}) scale(${GRAPH_STATE.zoom})`);
}

function inspectGraphNode(id) {
  const raw = REPORT.graphs[GRAPH_STATE.scope];
  const node = raw.nodes.find(n => n.id === id);
  if (!node) return;
  const uses = raw.edges.filter(e => e.from === id).map(e => e.to);
  const usedBy = raw.edges.filter(e => e.to === id).map(e => e.from);
  const drawer = document.getElementById('graphDrawer');
  drawer.style.display = 'block';
  drawer.innerHTML = `
    <div style="display:flex;justify-content:space-between;align-items:center;margin-bottom:8px;">
      <strong class="mono">${esc(node.label)}</strong>
      <button onclick="document.getElementById('graphDrawer').style.display='none'">x</button>
    </div>
    <div class="kpi-sub">Group: ${esc(node.group)} • Level ${node.Level ?? node.level} • LOC ${node.loc}</div>
    <div style="margin:8px 0;">${node.inCycle ? '<span class="pill pill-Fail">In Dependency Cycle</span>' : '<span class="pill pill-Pass">Acyclic</span>'}</div>
    <h4 style="margin:10px 0 4px;">Uses (${uses.length})</h4>
    <div class="mono" style="font-size:11px;max-height:140px;overflow:auto;">${uses.map(u => `<div>→ ${esc(u)}</div>`).join('') || 'None'}</div>
    <h4 style="margin:10px 0 4px;">Used By (${usedBy.length})</h4>
    <div class="mono" style="font-size:11px;max-height:140px;overflow:auto;">${usedBy.map(u => `<div>← ${esc(u)}</div>`).join('') || 'None'}</div>
  `;
}

function exportGraphSvg() {
  const svg = document.getElementById('graphSvg').outerHTML;
  const blob = new Blob([svg], { type: 'image/svg+xml' });
  const a = document.createElement('a');
  a.href = URL.createObjectURL(blob);
  a.download = `dependency-graph-${GRAPH_STATE.scope}.svg`;
  a.click();
}

function renderDsmTab(main) {
  const raw = REPORT.graphs[DSM_STATE.scope];
  const nodes = (DSM_STATE.scope === 'assemblies' ? raw.nodes.filter(n => !n.isThirdParty) : raw.nodes).slice(0, 60);
  const idSet = new Set(nodes.map(n => n.id));
  const edgeSet = new Set(raw.edges.filter(e => idSet.has(e.from) && idSet.has(e.to)).map(e => e.from + '->' + e.to));

  let headerCols = nodes.map((n, i) => `<th class="col-hdr" title="${esc(n.id)}">${i+1}. ${esc(n.label)}</th>`).join('');
  let rowsHtml = nodes.map((rowNode, r) => {
    const cells = nodes.map((colNode, c) => {
      if (r === c) return `<td class="dsm-diag">${r+1}</td>`;
      const rowUsesCol = edgeSet.has(rowNode.id + '->' + colNode.id);
      const colUsesRow = edgeSet.has(colNode.id + '->' + rowNode.id);
      if (rowUsesCol && colUsesRow) {
        return `<td class="dsm-cycle" title="MUTUAL CYCLE: ${esc(rowNode.label)} ↔ ${esc(colNode.label)}">⇄</td>`;
      }
      if (rowUsesCol) {
        return `<td class="dsm-uses" title="${esc(rowNode.label)} USES ${esc(colNode.label)}">→</td>`;
      }
      if (colUsesRow) {
        return `<td class="dsm-usedby" title="${esc(rowNode.label)} IS USED BY ${esc(colNode.label)}">↑</td>`;
      }
      return `<td></td>`;
    }).join('');
    return `<tr><th class="row-hdr" title="${esc(rowNode.id)}">${r+1}. ${esc(rowNode.label)}</th>${cells}</tr>`;
  }).join('');

  main.innerHTML = `
    <div class="card">
      <div class="toolbar">
        <label>Granularity:
          <select onchange="DSM_STATE.scope=this.value; renderDsmTab(document.getElementById('appMain'))">
            <option value="assemblies" ${DSM_STATE.scope==='assemblies'?'selected':''}>Assemblies</option>
            <option value="namespaces" ${DSM_STATE.scope==='namespaces'?'selected':''}>Namespaces</option>
            <option value="types" ${DSM_STATE.scope==='types'?'selected':''}>Types (Top 60)</option>
          </select>
        </label>
        <span class="pill" style="background:#15803d;color:#fff;">Green (→) Row Uses Column</span>
        <span class="pill" style="background:#1d4ed8;color:#fff;">Blue (↑) Row Is Used By Column</span>
        <span class="pill" style="background:#991b1b;color:#fff;">Red (⇄) Mutual Cycle</span>
      </div>
      <div class="dsm-wrap">
        <table class="dsm">
          <thead><tr><th class="row-hdr">Element</th>${headerCols}</tr></thead>
          <tbody>${rowsHtml}</tbody>
        </table>
      </div>
    </div>
  `;
}

function renderTreemapTab(main) {
  let currentNode = REPORT.treemap;
  for (const idx of TREEMAP_STATE.stack) {
    if (currentNode.children && currentNode.children[idx]) currentNode = currentNode.children[idx];
  }

  const breadcrumbs = [`<a href="#" style="color:var(--accent)" onclick="TREEMAP_STATE.stack=[];renderTreemapTab(document.getElementById('appMain'));return false;">${esc(REPORT.treemap.name)}</a>`];
  let walk = REPORT.treemap;
  TREEMAP_STATE.stack.forEach((idx, depth) => {
    walk = walk.children[idx];
    if (walk) {
      breadcrumbs.push(`<a href="#" style="color:var(--accent)" onclick="TREEMAP_STATE.stack=TREEMAP_STATE.stack.slice(0,${depth+1});renderTreemapTab(document.getElementById('appMain'));return false;">${esc(walk.name)}</a>`);
    }
  });

  main.innerHTML = `
    <div class="card">
      <div class="toolbar">
        <label>Size Metric:
          <select onchange="TREEMAP_STATE.areaMetric=this.value; renderTreemapStage()">
            <option value="loc" ${TREEMAP_STATE.areaMetric==='loc'?'selected':''}>Lines of Code</option>
            <option value="complexity" ${TREEMAP_STATE.areaMetric==='complexity'?'selected':''}>Cyclomatic Complexity</option>
            <option value="debtMinutes" ${TREEMAP_STATE.areaMetric==='debtMinutes'?'selected':''}>Technical Debt (min)</option>
            <option value="issuesCount" ${TREEMAP_STATE.areaMetric==='issuesCount'?'selected':''}>Issues Count</option>
          </select>
        </label>
        <label>Color Metric:
          <select onchange="TREEMAP_STATE.colorMetric=this.value; renderTreemapStage()">
            <option value="issuesCount" ${TREEMAP_STATE.colorMetric==='issuesCount'?'selected':''}>Issues Heatmap</option>
            <option value="debtMinutes" ${TREEMAP_STATE.colorMetric==='debtMinutes'?'selected':''}>Technical Debt</option>
            <option value="complexity" ${TREEMAP_STATE.colorMetric==='complexity'?'selected':''}>Cyclomatic Complexity</option>
            <option value="coveragePct" ${TREEMAP_STATE.colorMetric==='coveragePct'?'selected':''}>Coverage %</option>
          </select>
        </label>
        <div>Path: ${breadcrumbs.join(' / ')}</div>
      </div>
      <div id="treemapStage" class="treemap-stage"></div>
    </div>
  `;
  renderTreemapStage();
}

function renderTreemapStage() {
  const stage = document.getElementById('treemapStage');
  let root = REPORT.treemap;
  for (const idx of TREEMAP_STATE.stack) {
    if (root.children && root.children[idx]) root = root.children[idx];
  }
  const items = (root.children && root.children.length > 0 ? root.children : [root])
    .map((c, idx) => ({ node: c, idx, weight: Math.max(1, c[TREEMAP_STATE.areaMetric] || 1) }))
    .sort((a, b) => b.weight - a.weight);

  const W = stage.clientWidth || 1000, H = stage.clientHeight || 560;
  const rects = computeTreemapLayout(items, 0, 0, W, H);
  const maxColor = Math.max(1, ...items.map(i => i.node[TREEMAP_STATE.colorMetric] || 0));

  stage.innerHTML = rects.map(r => {
    const val = r.item.node[TREEMAP_STATE.colorMetric] || 0;
    const color = treemapColor(TREEMAP_STATE.colorMetric, val, maxColor);
    const hasKids = r.item.node.children && r.item.node.children.length > 0;
    return `<div class="tm-node" style="left:${r.x}px;top:${r.y}px;width:${r.w}px;height:${r.h}px;background:${color};"
      onmousemove="showTooltip(event, '<b>${esc(r.item.node.fullName)}</b><br>LOC: ${r.item.node.loc}<br>CC: ${r.item.node.complexity}<br>Debt: ${r.item.node.debtMinutes} min<br>Issues: ${r.item.node.issuesCount}<br>Coverage: ${r.item.node.coveragePct}%')"
      onmouseleave="hideTooltip()"
      onclick="${hasKids ? `TREEMAP_STATE.stack.push(${r.item.idx}); renderTreemapTab(document.getElementById('appMain'));` : ''}">
      ${r.w > 46 && r.h > 22 ? `<div class="tm-label">${esc(r.item.node.name)}</div>` : ''}
      ${r.w > 64 && r.h > 38 ? `<div class="tm-sub">${r.item.node[TREEMAP_STATE.areaMetric]}</div>` : ''}
    </div>`;
  }).join('');
}

function computeTreemapLayout(items, x, y, w, h) {
  if (items.length === 0 || w <= 0 || h <= 0) return [];
  if (items.length === 1) return [{ x, y, w, h, item: items[0] }];
  const total = items.reduce((s, i) => s + i.weight, 0);
  let half = 0, split = 1;
  for (let i = 0; i < items.length - 1; i++) {
    half += items[i].weight;
    split = i + 1;
    if (half >= total * 0.5) break;
  }
  const left = items.slice(0, split), right = items.slice(split);
  const ratio = half / total;
  if (w >= h) {
    const lw = Math.round(w * ratio);
    return [...computeTreemapLayout(left, x, y, lw, h), ...computeTreemapLayout(right, x + lw, y, w - lw, h)];
  } else {
    const lh = Math.round(h * ratio);
    return [...computeTreemapLayout(left, x, y, w, lh), ...computeTreemapLayout(right, x, y + lh, w, h - lh)];
  }
}

function treemapColor(metric, val, maxVal) {
  if (metric === 'coveragePct') {
    if (val >= 80) return '#15803d';
    if (val >= 50) return '#ca8a04';
    return '#b91c1c';
  }
  const ratio = Math.min(1, val / maxVal);
  if (val <= 0) return '#1e3a5f';
  const r = Math.round(30 + ratio * 195);
  const g = Math.round(135 - ratio * 100);
  const b = Math.round(160 - ratio * 130);
  return `rgb(${r},${g},${b})`;
}

function renderAvsITab(main) {
  const asms = REPORT.assemblies.filter(a => !a.isThirdParty);
  const W = 720, H = 520, pad = 55, plotW = W - pad * 2, plotH = H - pad * 2;
  const px = i => pad + i * plotW;
  const py = a => pad + (1 - a) * plotH;
  const maxLoc = Math.max(1, ...asms.map(a => a.nbLinesOfCode));

  const bubbles = asms.map(a => {
    const cx = px(a.instability), cy = py(a.abstractness);
    const r = Math.max(7, Math.min(28, 7 + Math.sqrt(a.nbLinesOfCode / maxLoc) * 20));
    const fill = a.normDistFromMainSeq > 0.5 ? '#ef4444' : a.normDistFromMainSeq > 0.3 ? '#f59e0b' : '#22c55e';
    return `<g>
      <circle cx="${cx}" cy="${cy}" r="${r}" fill="${fill}" fill-opacity="0.72" stroke="#fff" stroke-width="1.5"
        onmousemove="showTooltip(event,'<b>${esc(a.name)}</b><br>Abstractness (A): ${a.abstractness.toFixed(2)}<br>Instability (I): ${a.instability.toFixed(2)}<br>Distance (Dn): ${a.normDistFromMainSeq.toFixed(2)}<br>LOC: ${a.nbLinesOfCode}')"
        onmouseleave="hideTooltip()" />
      <text x="${cx}" y="${cy - r - 4}" text-anchor="middle" fill="#e2e8f0" font-size="11">${esc(a.name)}</text>
    </g>`;
  }).join('');

  main.innerHTML = `
    <div class="grid grid-2">
      <div class="card">
        <h3>Abstractness (A) vs. Instability (I)</h3>
        <svg viewBox="0 0 ${W} ${H}" style="width:100%;max-width:740px;background:#0b1120;border-radius:8px;border:1px solid var(--border);">
          <polygon points="${px(0)},${py(0)} ${px(0.45)},${py(0)} ${px(0)},${py(0.45)}" fill="rgba(239,68,68,0.18)" />
          <text x="${px(0.06)}" y="${py(0.08)}" fill="#f87171" font-size="11">Zone of Pain</text>
          <polygon points="${px(1)},${py(1)} ${px(0.55)},${py(1)} ${px(1)},${py(0.55)}" fill="rgba(245,158,11,0.18)" />
          <text x="${px(0.64)}" y="${py(0.92)}" fill="#fbbf24" font-size="11">Zone of Uselessness</text>
          <polygon points="${px(0)},${py(0.75)} ${px(0)},${py(1)} ${px(0.25)},${py(1)} ${px(1)},${py(0.25)} ${px(1)},${py(0)} ${px(0.75)},${py(0)}" fill="rgba(34,197,94,0.1)" />
          <line x1="${px(0)}" y1="${py(1)}" x2="${px(1)}" y2="${py(0)}" stroke="#22c55e" stroke-dasharray="6,4" stroke-width="1.8" />
          <rect x="${pad}" y="${pad}" width="${plotW}" height="${plotH}" fill="none" stroke="#475569" />
          <text x="${W/2}" y="${H-14}" text-anchor="middle" fill="#94a3b8" font-size="12">Instability (I = Ce / (Ca + Ce))</text>
          <text x="18" y="${H/2}" text-anchor="middle" fill="#94a3b8" font-size="12" transform="rotate(-90 18 ${H/2})">Abstractness (A)</text>
          ${bubbles}
        </svg>
      </div>
      <div class="card">
        <h3>Robert C. Martin Package Metrics</h3>
        <table>
          <thead><tr><th>Assembly</th><th class="num">Ca</th><th class="num">Ce</th><th class="num">A</th><th class="num">I</th><th class="num">Dn</th><th>Zone</th></tr></thead>
          <tbody>
            ${asms.map(a => {
              const zone = a.abstractness < 0.2 && a.instability < 0.2 ? 'Pain' : a.abstractness > 0.8 && a.instability > 0.8 ? 'Uselessness' : a.normDistFromMainSeq <= 0.3 ? 'Main Seq' : 'Off-Seq';
              const zPill = zone === 'Main Seq' ? 'Pass' : zone === 'Off-Seq' ? 'Warn' : 'Fail';
              return `<tr><td class="mono">${esc(a.name)}</td><td class="num">${a.afferentCoupling}</td><td class="num">${a.efferentCoupling}</td>
              <td class="num">${a.abstractness.toFixed(2)}</td><td class="num">${a.instability.toFixed(2)}</td><td class="num">${a.normDistFromMainSeq.toFixed(2)}</td>
              <td><span class="pill pill-${zPill}">${zone}</span></td></tr>`;
            }).join('')}
          </tbody>
        </table>
      </div>
    </div>
  `;
}

function renderGatesTab(main) {
  const catEntries = Object.entries(REPORT.debt.debtByCategoryMinutes);
  const maxCat = Math.max(1, ...catEntries.map(e => e[1]));
  const asmEntries = Object.entries(REPORT.debt.debtByAssemblyMinutes);
  const maxAsm = Math.max(1, ...asmEntries.map(e => e[1]));

  main.innerHTML = `
    <div class="grid grid-2" style="margin-bottom:14px;">
      <div class="card">
        <h3>Debt by Rule Category (minutes)</h3>
        ${catEntries.map(([k, v]) => `<div class="bar-row"><span>${esc(k)}</span><div class="bar-track"><div class="bar-fill" style="width:${Math.round(v/maxCat*100)}%"></div></div><span class="num mono">${v} min</span></div>`).join('') || '<p>No debt recorded.</p>'}
      </div>
      <div class="card">
        <h3>Debt by Assembly (minutes)</h3>
        ${asmEntries.map(([k, v]) => `<div class="bar-row"><span class="mono">${esc(k)}</span><div class="bar-track"><div class="bar-fill" style="width:${Math.round(v/maxAsm*100)}%;background:linear-gradient(90deg,#6366f1,#a78bfa)"></div></div><span class="num mono">${v} min</span></div>`).join('') || '<p>No debt recorded.</p>'}
      </div>
    </div>
    <div class="card">
      <h3>Quality Gates Evaluation (${REPORT.qualityGates.length})</h3>
      <div class="grid grid-2">
        ${REPORT.qualityGates.map(q => `<div class="rule-item">
          <div style="display:flex;justify-content:space-between;align-items:center;">
            <strong>${esc(q.id)} — ${esc(q.name)}</strong>
            <span class="pill pill-${esc(q.status)}">${esc(q.status)}: ${esc(q.valueString)}</span>
          </div>
          <div class="kpi-sub" style="margin:6px 0;">${esc(q.description)}</div>
          <pre class="code-box" style="margin:6px 0 0;">${esc(q.queryString)}</pre>
        </div>`).join('')}
      </div>
    </div>
  `;
}

function renderRulesTab(main) {
  const cats = ['ALL', ...new Set(REPORT.rules.map(r => r.category))];
  const filteredRules = REPORT.rules.filter(r => {
    if (RULES_FILTER.violatedOnly && !r.isViolated) return false;
    if (RULES_FILTER.category !== 'ALL' && r.category !== RULES_FILTER.category) return false;
    if (RULES_FILTER.search && !(r.id + ' ' + r.name + ' ' + r.category).toLowerCase().includes(RULES_FILTER.search.toLowerCase())) return false;
    return true;
  });

  const filteredIssues = REPORT.issues.filter(i => {
    if (ISSUES_FILTER.severity !== 'ALL' && i.severity !== ISSUES_FILTER.severity) return false;
    if (ISSUES_FILTER.diff !== 'ALL' && i.diffStatus !== ISSUES_FILTER.diff) return false;
    if (ISSUES_FILTER.search && !(i.ruleId + ' ' + i.codeElementFullName + ' ' + i.explanation).toLowerCase().includes(ISSUES_FILTER.search.toLowerCase())) return false;
    return true;
  });

  main.innerHTML = `
    <div class="grid grid-2">
      <div class="card">
        <h3>Rules (${filteredRules.length} / ${REPORT.rules.length})</h3>
        <div class="toolbar">
          <input placeholder="Filter rules..." value="${esc(RULES_FILTER.search)}" oninput="RULES_FILTER.search=this.value; renderRulesTab(document.getElementById('appMain'))" />
          <select onchange="RULES_FILTER.category=this.value; renderRulesTab(document.getElementById('appMain'))">
            ${cats.map(c => `<option value="${esc(c)}" ${RULES_FILTER.category===c?'selected':''}>${esc(c)}</option>`).join('')}
          </select>
          <label><input type="checkbox" ${RULES_FILTER.violatedOnly?'checked':''} onchange="RULES_FILTER.violatedOnly=this.checked; renderRulesTab(document.getElementById('appMain'))" /> Violated only</label>
        </div>
        <div class="scroll-box" style="padding:8px;">
          ${filteredRules.map(r => `<div class="rule-item">
            <div class="rule-head" onclick="const b=this.nextElementSibling; b.style.display=b.style.display==='block'?'none':'block'">
              <div>
                <span class="mono" style="color:var(--accent)">${esc(r.id)}</span>
                <strong>${esc(r.name)}</strong>
                ${r.isCritical ? '<span class="pill pill-Critical">Critical</span>' : ''}
              </div>
              <div>
                <span class="pill ${r.isViolated?'pill-Fail':'pill-Pass'}">${r.activeIssuesCount} issues (${r.totalDebtMinutes}m)</span>
              </div>
            </div>
            <div class="rule-body">
              <p>${esc(r.description)}</p>
              <p><strong>How to fix:</strong> ${esc(r.howToFix)}</p>
              <pre class="code-box">${esc(r.queryString)}</pre>
              ${LIVE_MODE ? `<button onclick="openRuleInEditor('${esc(r.id)}')">Run in CQLinq Editor</button>` : ''}
            </div>
          </div>`).join('') || '<p>No matching rules.</p>'}
        </div>
      </div>

      <div class="card">
        <h3>Issues (${filteredIssues.length})</h3>
        <div class="toolbar">
          <input placeholder="Search element or rule..." value="${esc(ISSUES_FILTER.search)}" oninput="ISSUES_FILTER.search=this.value; renderRulesTab(document.getElementById('appMain'))" />
          <select onchange="ISSUES_FILTER.severity=this.value; renderRulesTab(document.getElementById('appMain'))">
            ${['ALL','Blocker','Critical','High','Medium','Low'].map(s => `<option value="${s}" ${ISSUES_FILTER.severity===s?'selected':''}>${s}</option>`).join('')}
          </select>
          <select onchange="ISSUES_FILTER.diff=this.value; renderRulesTab(document.getElementById('appMain'))">
            ${['ALL','New','Existing'].map(d => `<option value="${d}" ${ISSUES_FILTER.diff===d?'selected':''}>${d}</option>`).join('')}
          </select>
        </div>
        <div class="scroll-box">
          <table>
            <thead><tr><th>Sev</th><th>Rule</th><th>Code Element</th><th>Explanation</th><th class="num">Debt</th></tr></thead>
            <tbody>
              ${filteredIssues.slice(0, 300).map(i => `<tr>
                <td><span class="pill pill-${esc(i.severity)}">${esc(i.severity)}</span>${i.diffStatus==='New'?' <span class="pill pill-New">NEW</span>':''}</td>
                <td class="mono">${esc(i.ruleId)}</td>
                <td class="mono">${esc(i.codeElementFullName)}${i.filePath && LIVE_MODE ? `<div><a href="#" style="color:var(--accent)" onclick="viewSource('${esc(i.filePath.replace(/\\/g,'\\\\'))}', ${i.line||1});return false;">View line ${i.line||1}</a></div>` : (i.line ? `<div class="kpi-sub">line ${i.line}</div>` : '')}</td>
                <td>${esc(i.explanation)}</td>
                <td class="num mono">${i.debtMinutes}m</td>
              </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  `;
}

function renderExplorerTab(main) {
  const q = EXPLORER_STATE.search.toLowerCase();
  const kind = EXPLORER_STATE.kind;
  let tableHtml = '';

  if (kind === 'types') {
    const rows = REPORT.types.filter(t => !q || t.fullName.toLowerCase().includes(q)).slice(0, 300);
    tableHtml = `<table><thead><tr><th>Type</th><th>Kind</th><th>Vis</th><th class="num">LOC</th><th class="num">Methods</th><th class="num">CC</th><th class="num">DIT</th><th class="num">LCOMHS</th><th class="num">Rank</th></tr></thead>
      <tbody>${rows.map(t => `<tr><td class="mono">${esc(t.fullName)}</td><td>${esc(t.kind)}</td><td>${esc(t.visibility)}</td><td class="num">${t.nbLinesOfCode}</td><td class="num">${t.nbMethods}</td><td class="num">${t.cyclomaticComplexity}</td><td class="num">${t.depthOfInheritance}</td><td class="num">${t.lcomhs.toFixed(2)}</td><td class="num">${t.rank.toFixed(2)}</td></tr>`).join('')}</tbody></table>`;
  } else if (kind === 'methods') {
    const rows = REPORT.methods.filter(m => !q || m.signature.toLowerCase().includes(q)).slice(0, 300);
    tableHtml = `<table><thead><tr><th>Method Signature</th><th>Vis</th><th class="num">LOC</th><th class="num">IL</th><th class="num">CC</th><th class="num">Nest</th><th class="num">Params</th><th class="num">Cov %</th></tr></thead>
      <tbody>${rows.map(m => `<tr><td class="mono">${esc(m.signature)}</td><td>${esc(m.visibility)}</td><td class="num">${m.nbLinesOfCode}</td><td class="num">${m.nbILInstructions}</td><td class="num">${m.cyclomaticComplexity}</td><td class="num">${m.sourceNestingDepth}</td><td class="num">${m.nbParameters}</td><td class="num">${m.percentageCoverage}%</td></tr>`).join('')}</tbody></table>`;
  } else {
    const rows = REPORT.namespaces.filter(n => !q || n.fullName.toLowerCase().includes(q)).slice(0, 300);
    tableHtml = `<table><thead><tr><th>Namespace</th><th>Assembly</th><th class="num">Types</th><th class="num">LOC</th><th class="num">Uses</th><th class="num">UsedBy</th><th>Cycle</th></tr></thead>
      <tbody>${rows.map(n => `<tr><td class="mono">${esc(n.fullName)}</td><td class="mono">${esc(n.assemblyName)}</td><td class="num">${n.nbTypes}</td><td class="num">${n.nbLinesOfCode}</td><td class="num">${n.nbNamespacesUsed}</td><td class="num">${n.nbNamespacesUsingMe}</td><td>${n.containsTypeCycle?'Yes':'No'}</td></tr>`).join('')}</tbody></table>`;
  }

  main.innerHTML = `
    <div class="card">
      <div class="toolbar">
        <select onchange="EXPLORER_STATE.kind=this.value; renderExplorerTab(document.getElementById('appMain'))">
          <option value="types" ${kind==='types'?'selected':''}>Types (${REPORT.types.length})</option>
          <option value="methods" ${kind==='methods'?'selected':''}>Top Methods (${REPORT.methods.length})</option>
          <option value="namespaces" ${kind==='namespaces'?'selected':''}>Namespaces (${REPORT.namespaces.length})</option>
        </select>
        <input style="min-width:280px" placeholder="Filter by full name..." value="${esc(EXPLORER_STATE.search)}" oninput="EXPLORER_STATE.search=this.value; renderExplorerTab(document.getElementById('appMain'))" />
      </div>
      <div class="scroll-box">${tableHtml}</div>
    </div>
  `;
}

function renderTrendsTab(main) {
  const pts = REPORT.trends?.dataPoints || [];
  if (pts.length === 0) {
    main.innerHTML = `<div class="card"><h3>Trend History</h3><p>No trend history points logged yet. Pass <code>--trends trends.json</code> during CLI analysis runs to accumulate historical trend charts.</p></div>`;
    return;
  }

  const series = [
    { key: 'LinesOfCode', label: 'Lines of Code', color: '#38bdf8' },
    { key: 'TotalIssues', label: 'Active Issues', color: '#f59e0b' },
    { key: 'TechnicalDebtHours', label: 'Technical Debt (Hours)', color: '#ef4444' }
  ];

  const charts = series.map(s => {
    const vals = pts.map(p => p.metrics[s.key] ?? 0);
    const maxV = Math.max(1, ...vals);
    const W = 420, H = 170, pad = 28;
    const coords = vals.map((v, i) => {
      const x = pts.length === 1 ? W / 2 : pad + (i / (pts.length - 1)) * (W - pad * 2);
      const y = H - pad - (v / maxV) * (H - pad * 2);
      return `${x},${y}`;
    }).join(' ');
    const dots = vals.map((v, i) => {
      const x = pts.length === 1 ? W / 2 : pad + (i / (pts.length - 1)) * (W - pad * 2);
      const y = H - pad - (v / maxV) * (H - pad * 2);
      return `<circle cx="${x}" cy="${y}" r="4" fill="${s.color}" />`;
    }).join('');
    return `<div class="card">
      <h3>${esc(s.label)}</h3>
      <svg viewBox="0 0 ${W} ${H}" style="width:100%;background:#0b1120;border-radius:6px;border:1px solid var(--border);">
        ${pts.length > 1 ? `<polyline points="${coords}" fill="none" stroke="${s.color}" stroke-width="2.2" />` : ''}
        ${dots}
      </svg>
    </div>`;
  }).join('');

  main.innerHTML = `
    <div class="grid grid-4" style="margin-bottom:14px;">${charts}</div>
    <div class="card">
      <h3>Trend Snapshots (${pts.length})</h3>
      <div class="scroll-box">
        <table>
          <thead><tr><th>Timestamp</th><th class="num">LOC</th><th class="num">Types</th><th class="num">Issues</th><th class="num">Debt (h)</th><th class="num">Avg CC</th><th class="num">Cov %</th></tr></thead>
          <tbody>
            ${pts.map(p => `<tr>
              <td class="mono">${esc(p.timestamp)}</td>
              <td class="num">${p.metrics.LinesOfCode ?? 0}</td>
              <td class="num">${p.metrics.TypesCount ?? 0}</td>
              <td class="num">${p.metrics.TotalIssues ?? 0}</td>
              <td class="num">${p.metrics.TechnicalDebtHours ?? 0}</td>
              <td class="num">${p.metrics.AvgCyclomaticComplexity ?? 0}</td>
              <td class="num">${p.metrics.PercentageCoverage ?? 0}%</td>
            </tr>`).join('')}
          </tbody>
        </table>
      </div>
    </div>
  `;
}

function renderCqlinqTab(main) {
  const defaultQuery = `from t in JustMyCode.Types\norderby t.NbLinesOfCode descending\nselect new {\n    t,\n    t.NbLinesOfCode,\n    t.NbMethods,\n    t.CyclomaticComplexity,\n    t.LCOMHS,\n    t.Rank\n}`;
  const opts = QUERY_TEMPLATES.map((t, i) => `<option value="${i}">${esc(t.name)}</option>`).join('');

  main.innerHTML = `
    <div class="card">
      <h3>Live Roslyn CQLinq Query Editor</h3>
      <div class="toolbar">
        <select id="tplSelect" onchange="if(this.value!=='') document.getElementById('cqlEditor').value = QUERY_TEMPLATES[this.value].query;">
          <option value="">-- Load Template / Built-in Rule --</option>
          ${opts}
        </select>
        <button class="primary" onclick="runLiveCqlinq()">Execute Query (Ctrl+Enter)</button>
        <span id="cqlStatus" class="kpi-sub"></span>
      </div>
      <textarea id="cqlEditor" rows="9" style="width:100%;font-family:var(--font-mono);background:#0b1120;color:#bae6fd;padding:10px;">${esc(defaultQuery)}</textarea>
      <div id="cqlResults" style="margin-top:12px;"></div>
    </div>
  `;
  document.getElementById('cqlEditor').onkeydown = e => { if (e.ctrlKey && e.key === 'Enter') runLiveCqlinq(); };
}

function openRuleInEditor(ruleId) {
  const rule = REPORT.rules.find(r => r.id === ruleId);
  if (!rule) return;
  switchTab('cqlinq');
  document.getElementById('cqlEditor').value = rule.queryString;
  runLiveCqlinq();
}

async function runLiveCqlinq() {
  const q = document.getElementById('cqlEditor').value;
  const statusEl = document.getElementById('cqlStatus');
  const resEl = document.getElementById('cqlResults');
  statusEl.textContent = 'Compiling & executing...';
  const resp = await fetch('/api/query', { method: 'POST', headers: {'Content-Type':'application/json'}, body: JSON.stringify({ query: q }) });
  const data = await resp.json();
  if (!data.success) {
    statusEl.textContent = 'Compilation / Execution failed';
    resEl.innerHTML = `<pre class="code-box" style="color:#fca5a5;">${(data.diagnostics||[]).map(d => `Line ${d.line}:${d.column} [${d.severity}] ${d.message}`).join('\n')}</pre>`;
    return;
  }
  statusEl.textContent = `${data.totalCount} row(s) in ${data.elapsedMs} ms`;
  if (data.rows.length === 0) {
    resEl.innerHTML = `<p class="kpi-sub">Query returned 0 rows.</p>`;
    return;
  }
  resEl.innerHTML = `<div class="scroll-box"><table>
    <thead><tr>${data.columns.map(c => `<th>${esc(c)}</th>`).join('')}</tr></thead>
    <tbody>${data.rows.map(r => `<tr>${data.columns.map(c => `<td class="mono">${esc(r[c])}</td>`).join('')}</tr>`).join('')}</tbody>
  </table></div>`;
}

function openAnalyzeModal() {
  openModal('Analyze Target (.sln, .slnx, .csproj, .ndproj, .dll)', `
    <div style="display:grid;gap:10px;">
      <label>Target Path:<br><input id="azPath" style="width:100%" value="${esc(REPORT?.summary?.targetPath || '')}" /></label>
      <label>TargetFramework Override (optional, e.g. net9.0, net10.0):<br><input id="azTfm" style="width:100%" /></label>
      <label>Baseline Snapshot Path (optional):<br><input id="azBase" style="width:100%" /></label>
      <label><input type="checkbox" id="azBuild" /> Build target with <code>dotnet build</code> before analyzing</label>
      <div><button class="primary" onclick="submitAnalyze()">Run Analysis</button> <span id="azMsg" class="kpi-sub"></span></div>
    </div>
  `);
}

async function submitAnalyze() {
  document.getElementById('azMsg').textContent = 'Analyzing...';
  const resp = await fetch('/api/analyze', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      targetPath: document.getElementById('azPath').value,
      tfm: document.getElementById('azTfm').value || null,
      baselinePath: document.getElementById('azBase').value || null,
      build: document.getElementById('azBuild').checked
    })
  });
  if (!resp.ok) {
    document.getElementById('azMsg').textContent = 'Error: ' + await resp.text();
    return;
  }
  REPORT = await resp.json();
  closeModal();
  renderHeaderActions();
  renderActiveTab();
}

async function saveBaseline() {
  const path = prompt('Save baseline snapshot path:', 'baseline.ndsnapshot');
  if (!path) return;
  const resp = await fetch('/api/baseline/save', { method: 'POST', headers: {'Content-Type':'application/json'}, body: JSON.stringify({ path }) });
  alert(resp.ok ? 'Saved baseline snapshot!' : 'Failed: ' + await resp.text());
}

async function viewSource(file, line) {
  const resp = await fetch(`/api/source?file=${encodeURIComponent(file)}&line=${line}`);
  if (!resp.ok) { alert('Source unavailable'); return; }
  const data = await resp.json();
  const linesHtml = data.lines.map(l => `<div style="${l.number===line?'background:rgba(56,189,248,0.22);':''}"><span style="color:var(--muted);display:inline-block;width:44px;">${l.number}</span>${esc(l.text)}</div>`).join('');
  openModal(`${file}:${line}`, `<pre class="code-box">${linesHtml}</pre>`);
}

initApp();
</script>
</body>
</html>
""";
}
