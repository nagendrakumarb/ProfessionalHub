/* Static-host compatible scheduler worker. It runs while the app is open and
   reconciles missed note occurrences after re-entry; it cannot run after tab close. */
let schedules = [];
let inventory = [];
const alertedStock = new Map();
let vaultDates = [];
const alertedVault = new Set();
let lastEvaluated = 0;
let timer;

function validCron(expression) {
  const fields = String(expression || "").trim().split(/\s+/);
  if (fields.length !== 5) return false;
  const ranges = [[0,59],[0,23],[1,31],[1,12],[0,7]];
  return fields.every((field, index) => field.split(",").every(part => {
    const step = part.split("/"); if (step.length > 2 || step.length === 2 && (!/^\d+$/.test(step[1]) || +step[1] < 1)) return false;
    const range = step[0].split("-");
    return range.every(value => value === "*" || /^\d+$/.test(value) && +value >= ranges[index][0] && +value <= ranges[index][1]) && (range.length < 2 || +range[0] <= +range[1]);
  }));
}
function matchesField(field, value, index) {
  return field.split(",").some(part => {
    const [base, stepText] = part.split("/"); const step = stepText ? Number(stepText) : 1;
    if (base === "*") return value % step === 0;
    const bounds = base.split("-").map(Number); const low = bounds[0], high = bounds.length === 2 ? bounds[1] : (stepText ? [59,23,31,12,7][index] : low);
    const actual = index === 4 && value === 0 && high === 7 ? 7 : value;
    return actual >= low && actual <= high && (actual-low)%step === 0;
  });
}
function matchesCron(expression, date) {
  if (!validCron(expression)) return false;
  const f = expression.trim().split(/\s+/), v = [date.getMinutes(),date.getHours(),date.getDate(),date.getMonth()+1,date.getDay()];
  if (!matchesField(f[0],v[0],0) || !matchesField(f[1],v[1],1) || !matchesField(f[3],v[3],3)) return false;
  const dom = f[2] === "*", dow = f[4] === "*";
  return dom && dow || dom ? matchesField(f[4],v[4],4) : dow ? matchesField(f[2],v[2],2) : matchesField(f[2],v[2],2) || matchesField(f[4],v[4],4);
}
function inWindow(note, date) {
  const day = [date.getFullYear(),String(date.getMonth()+1).padStart(2,"0"),String(date.getDate()).padStart(2,"0")].join("-");
  return day >= (note.startDate || "0000-00-00") && (note.noExpiry || day <= (note.endDate || "9999-99-99"));
}
function dueAt(note, date) {
  if (!note.isScheduled || !inWindow(note,date)) return false;
  if (note.repeatMode === "once") {
    if (!note.scheduledAtLocal) return false;
    const planned = new Date(note.scheduledAtLocal);
    return planned.getFullYear()===date.getFullYear() && planned.getMonth()===date.getMonth() && planned.getDate()===date.getDate() && planned.getHours()===date.getHours() && planned.getMinutes()===date.getMinutes();
  }
  return matchesCron(note.cron,date);
}
function evaluate() {
  const now = new Date(); const currentMinute = new Date(now.getFullYear(),now.getMonth(),now.getDate(),now.getHours(),now.getMinutes()).getTime();
  const first = Math.max(lastEvaluated + 60000, currentMinute - 90 * 86400000);
  const fired = new Map(); const missed = new Map();
  for (let time = first; time <= currentMinute; time += 60000) {
    const date = new Date(time);
    for (const note of schedules) if (dueAt(note,date)) {
      if (time < currentMinute) { const previous=missed.get(note.id);missed.set(note.id,{id:note.id,title:note.title||"Reminder",body:note.body||"",scheduledLocal:date.toISOString(),missedCount:(previous?.missedCount||0)+1}); }
      else fired.set(note.id,note);
    }
  }
  if (fired.size) postMessage({ type:"due", notes:[...fired.values()] });
  if (missed.size) postMessage({ type:"missed", reminders:[...missed.values()] });
  evaluateInventory();
  evaluateVaultDates();
  lastEvaluated = Math.max(lastEvaluated,currentMinute);
  postMessage({ type:"checkpoint", utc:new Date(lastEvaluated).toISOString() });
}
function evaluateInventory() {
  const due = [];
  for (const item of inventory) {
    const low = Number(item.quantity) <= Number(item.lowStockThreshold) || Number(item.dailyUseRate) > 0 && Number(item.quantity) - Number(item.dailyUseRate) * Number(item.supplierLeadDays) <= Number(item.lowStockThreshold);
    if (!low) { alertedStock.delete(item.id); continue; }
    if (item.alertState === "dismissed") continue;
    if (item.snoozedUntilUtc && Date.parse(item.snoozedUntilUtc) > Date.now()) { alertedStock.delete(item.id); continue; }
    const signature = `${item.id}:${item.updatedUtc || ""}`;
    if (alertedStock.get(item.id) === signature) continue;
    alertedStock.set(item.id,signature); due.push(item);
  }
  if (due.length) postMessage({ type:"inventoryDue", items:due });
}
function evaluateVaultDates() {
  const today=new Date();today.setHours(0,0,0,0);const due=[];
  for(const item of vaultDates){if(!item.date)continue;const prefix=`${item.recordId}:${item.kind}:${item.date}:`;if(item.acknowledged)continue;if(item.snoozedUntilUtc&&Date.parse(item.snoozedUntilUtc)>Date.now()){for(const key of alertedVault)if(key.startsWith(prefix))alertedVault.delete(key);continue;}const date=new Date(`${item.date}T00:00:00`);if(Number.isNaN(date.getTime()))continue;const days=Math.round((date-today)/86400000);if(days>30)continue;
    const stage=days<0?"Overdue":days===0?"Due":days===1?"1 day":days<=7?"7 days":"30 days";const key=`${prefix}${stage}`;if(alertedVault.has(key))continue;alertedVault.add(key);due.push({...item,days,stage});
  }
  if(due.length)postMessage({type:"vaultDue",items:due});
}
self.onmessage = event => {
  if (event.data?.type === "inventory") { inventory = Array.isArray(event.data.items) ? event.data.items : []; evaluateInventory(); return; }
  if (event.data?.type === "vaultDates") { vaultDates = Array.isArray(event.data.items) ? event.data.items : []; evaluateVaultDates(); return; }
  if (event.data?.type !== "configure") return;
  schedules = Array.isArray(event.data.notes) ? event.data.notes : [];
  const parsed = Date.parse(event.data.lastRunUtc || "");
  lastEvaluated = Number.isFinite(parsed) ? Math.floor(parsed / 60000) * 60000 : Date.now() - 60000;
  if (timer) {
    clearInterval(timer);
    timer = null;
  }

  // Inventory and vault checks are event-driven by their update messages.
  // Keep the minute timer only while at least one scheduled reminder exists.
  evaluate();
  if (schedules.some(note => note && note.isScheduled)) {
    timer = setInterval(evaluate, 60000);
  }
};
