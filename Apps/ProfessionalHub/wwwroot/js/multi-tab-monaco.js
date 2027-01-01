const CDN = "https://cdn.jsdelivr.net/npm/monaco-editor@0.52.2/min/vs";
let loader;
function loadMonaco() {
  if (window.monaco?.editor) return Promise.resolve(window.monaco);
  if (loader) return loader;
  loader = new Promise((resolve, reject) => {
    const script = document.createElement("script"); script.src = `${CDN}/loader.js`; script.async = true;
    script.onload = () => {
      if (!window.require) { reject(new Error("The Monaco loader did not initialize. Check the network and Content Security Policy.")); return; }
      window.require.config({ paths: { vs: CDN } });
      window.require(["vs/editor/editor.main"], () => window.monaco?.editor ? resolve(window.monaco) : reject(new Error("Monaco loaded without its editor module.")), reject);
    };
    script.onerror = () => reject(new Error("The Monaco loader could not be downloaded. Check the network and Content Security Policy."));
    document.head.appendChild(script);
  });
  return loader;
}
const instances = new WeakMap();
export async function initialize(host, dotnet, text, zoom) {
  const monaco = await loadMonaco();
  const editor = monaco.editor.create(host, { value: text ?? "", language: "plaintext", automaticLayout: true, minimap: { enabled: false }, wordWrap: "off", fontSize: 14, scrollBeyondLastLine: false, multiCursorModifier: "ctrlCmd", scrollbar: { alwaysConsumeMouseWheel: false } });
  const state = { editor, zoom, suppressChange: false };
  const change = editor.onDidChangeModelContent(() => { updateOverflow(host); if (!state.suppressChange) dotnet.invokeMethodAsync("EditorChanged", editor.getValue()); });
  const wheel = event => { if (event.ctrlKey) { event.preventDefault(); const factor = event.deltaY < 0 ? 1.05 : .95; setZoom(host, Math.max(.5, Math.min(2.5, (instances.get(host)?.zoom ?? 1) * factor))); } };
  host.addEventListener("wheel", wheel, { passive: false });
  let columnAnchor = null;
  const columnKeys = event => {
    if (!(event.altKey && event.shiftKey) || !["ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight"].includes(event.key)) { if (!event.altKey || !event.shiftKey) columnAnchor = null; return; }
    event.preventDefault(); event.stopPropagation();
    const position = editor.getPosition();
    if (!columnAnchor) columnAnchor = { line: position.lineNumber, column: position.column };
    let line = position.lineNumber, column = position.column;
    if (event.key === "ArrowUp") line--; if (event.key === "ArrowDown") line++;
    if (event.key === "ArrowLeft") column--; if (event.key === "ArrowRight") column++;
    line = Math.max(1, Math.min(modelLineCount(editor), line)); column = Math.max(1, column);
    const first = Math.min(columnAnchor.line, line), last = Math.max(columnAnchor.line, line);
    const left = Math.min(columnAnchor.column, column), right = Math.max(columnAnchor.column, column);
    const model = editor.getModel(), rectangular = [];
    for (let n = first; n <= last; n++) { const max = model.getLineMaxColumn(n), a = Math.min(left, max), b = Math.min(Math.max(a, right), max); rectangular.push(new window.monaco.Selection(n, a, n, b)); }
    const active = rectangular.findIndex(selection => selection.startLineNumber === line);
    if (active > 0) rectangular.unshift(...rectangular.splice(active, 1));
    editor.setSelections(rectangular);
  };
  host.addEventListener("keydown", columnKeys, true);
  const resize = new ResizeObserver(() => updateOverflow(host)); resize.observe(host);
  editor.addCommand(monaco.KeyCode.Tab, () => shiftSelectedLines(host, false));
  editor.addCommand(monaco.KeyMod.Shift | monaco.KeyCode.Tab, () => shiftSelectedLines(host, true));
  editor.addCommand(monaco.KeyMod.Alt | monaco.KeyCode.UpArrow, () => moveSelectedLines(host, -1));
  editor.addCommand(monaco.KeyMod.Alt | monaco.KeyCode.DownArrow, () => moveSelectedLines(host, 1));
  editor.addCommand(monaco.KeyCode.Escape, () => { const position = editor.getPosition(); if (position) editor.setSelection(new window.monaco.Selection(position.lineNumber, position.column, position.lineNumber, position.column)); columnAnchor = null; });
  Object.assign(state, { change, wheel, columnKeys, resize });
  instances.set(host, state); setZoom(host, zoom);
}
function modelLineCount(editor) { return editor.getModel()?.getLineCount() ?? 1; }
export function setValue(host, value) {
  const state = instances.get(host); if (!state) return;
  const editor = state.editor, next = value ?? "";
  if (editor.getValue() === next) return;
  const selections = editor.getSelections() ?? [], position = editor.getPosition(), top = editor.getScrollTop(), left = editor.getScrollLeft();
  state.suppressChange = true;
  try {
    editor.setValue(next);
    const model = editor.getModel();
    if (selections.length && model) {
      editor.setSelections(selections.map(s => {
        const startLine = Math.min(s.startLineNumber, model.getLineCount()), endLine = Math.min(s.endLineNumber, model.getLineCount());
        const startColumn = Math.min(s.startColumn, model.getLineMaxColumn(startLine)), endColumn = Math.min(s.endColumn, model.getLineMaxColumn(endLine));
        return new window.monaco.Selection(startLine, startColumn, endLine, endColumn);
      }));
    } else if (position && model) editor.setPosition({ lineNumber: Math.min(position.lineNumber, model.getLineCount()), column: Math.min(position.column, model.getLineMaxColumn(Math.min(position.lineNumber, model.getLineCount()))) });
    editor.setScrollTop(top); editor.setScrollLeft(left);
  } finally { state.suppressChange = false; }
  updateOverflow(host);
}
export function setZoom(host, zoom) { const state = instances.get(host); if (!state) return; state.zoom = zoom; state.editor.updateOptions({ fontSize: Math.round(14 * zoom) }); state.editor.layout(); updateOverflow(host); }
export function alignSelectedLines(host) {
  const state = instances.get(host); if (!state) return;
  const editor = state.editor; const selections = editor.getSelections(); if (!selections?.length) return;
  const model = editor.getModel(); const lines = [];
  const start = Math.min(...selections.map(x => x.startLineNumber)), end = Math.max(...selections.map(x => x.endLineNumber));
  const left = Math.min(...selections.map(x => Math.min(x.startColumn, x.endColumn))) - 1, right = Math.max(...selections.map(x => Math.max(x.startColumn, x.endColumn))) - 1;
  const prefix = [], suffix = [], selected = [];
  for (let n = start; n <= end; n++) {
    const line = model.getLineContent(n), a = Math.min(left, line.length), b = Math.min(Math.max(a, right), line.length);
    prefix.push(line.slice(0, a)); suffix.push(line.slice(b)); selected.push(line.slice(a, b));
  }
  const moved = selected.reverse(); const width = Math.max(0, ...moved.map(x => x.length));
  const aligned = moved.map(x => x.padEnd(width));
  const replacement = prefix.map((p, i) => `${p.trimEnd()}${p.length < left ? " ".repeat(left - p.length) : ""}${aligned[i]}${suffix[i]}`).join("\n");
  editor.executeEdits("bounded-reorder-align", [{ range: new window.monaco.Range(start, 1, end, model.getLineMaxColumn(end)), text: replacement, forceMoveMarkers: true }]);
  updateOverflow(host);
}
export function shiftSelectedLines(host, outdent) {
  const state = instances.get(host); if (!state) return;
  const editor = state.editor, model = editor.getModel(), selections = editor.getSelections(); if (!selections?.length) return;
  const selection = selections[0];
  if (selection.isEmpty()) {
    const line=selection.startLineNumber, column=selection.startColumn, content=model.getLineContent(line);
    if(outdent){const changed=content.startsWith("\t")?content.slice(1):content.replace(/^ {1,4}/,"");editor.executeEdits("line-outdent",[{range:new window.monaco.Range(line,1,line,model.getLineMaxColumn(line)),text:changed}]);}
    else editor.executeEdits("line-indent",[{range:new window.monaco.Range(line,column,line,column),text:"\t"}]);
    return;
  }
  const start = Math.min(...selections.map(x => x.startLineNumber)), end = Math.max(...selections.map(x => x.endLineNumber)), edits = [];
  for (let line = start; line <= end; line++) {
    const text = model.getLineContent(line); let changed;
    if (outdent) changed = text.startsWith("\t") ? text.slice(1) : text.replace(/^ {1,4}/, "");
    else changed = "\t" + text;
    edits.push({ range: new window.monaco.Range(line, 1, line, model.getLineMaxColumn(line)), text: changed, forceMoveMarkers: true });
  }
  editor.executeEdits("group-indent", edits); editor.setSelection(new window.monaco.Selection(start, 1, end, model.getLineMaxColumn(end))); updateOverflow(host);
}
function moveSelectedLines(host, direction) {
  const state = instances.get(host); if (!state) return;
  const editor = state.editor, model = editor.getModel(), s = editor.getSelection(); if (!s) return;
  const selections = editor.getSelections() ?? [s];
  const start = Math.min(...selections.map(x => x.startLineNumber)), end = Math.max(...selections.map(x => x.endLineNumber)), target = direction < 0 ? start - 1 : end + 1;
  if (target < 1 || target > model.getLineCount()) return;
  const lines = model.getLinesContent(); const block = lines.splice(start - 1, end - start + 1); lines.splice(direction < 0 ? start - 2 : start, 0, ...block);
  editor.setValue(lines.join("\n")); const nextStart = direction < 0 ? start - 1 : start + 1;
  editor.setSelection(new window.monaco.Selection(nextStart, 1, nextStart + block.length - 1, model.getLineMaxColumn(Math.min(model.getLineCount(), nextStart + block.length - 1))));
}
function updateOverflow(host) {
  const state = instances.get(host); if (!state) return;
  const editor = state.editor, model = editor.getModel(); if (!model) return;
  const width = model.getLinesContent().reduce((maximum,line)=>Math.max(maximum,line.length),0) * 8 * state.zoom;
  const height = model.getLineCount() * 20 * state.zoom;
  host.style.overflowX = width > host.clientWidth ? "auto" : "hidden";
  host.style.overflowY = height > host.clientHeight ? "auto" : "hidden";
}
export function dispose(host) { const state = instances.get(host); if (!state) return; state.change.dispose(); state.resize.disconnect(); host.removeEventListener("wheel", state.wheel); host.removeEventListener("keydown", state.columnKeys, true); state.editor.dispose(); instances.delete(host); }
