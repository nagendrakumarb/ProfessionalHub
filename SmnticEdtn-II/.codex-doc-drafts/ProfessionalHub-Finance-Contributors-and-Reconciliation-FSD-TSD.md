# Personal Finance Workspace: Contributors and Bill Reconciliation

**Status:** Implemented in the current WebAssembly workspace; pending guided UAT.

## 1. Functional requirements

### Contributors and allocation

- A signed-in user with the Income and expenditure feature enabled can create named contributors for a household or shared activity.
- A contributor can be archived and restored. Archiving does not remove historic assignments.
- Assign a whole income or expense record by dragging it onto a contributor. Select multiple records and drag one selected record to assign the batch together.
- A bill with item lines can be assigned as a whole. Its individual lines can then be dragged to other contributors to reflect who bought or paid for each item.
- An item or record can be moved to the Unassigned drop zone. Touch users can select records or a bill line and tap an assignment action.
- Monthly summary values stay visible: income, expenditure, balance, and unassigned amount. Contributor cards show attributed income, paid expense, and net.
- Assignment changes save to the current Data Source immediately. Transaction amounts do not change when ownership is reassigned.

### Bill review and reconciliation

- Create an expense from manual entry, pasted bill text, CSV, TXT, or locally extracted PDF/DOCX text.
- Text extraction may suggest receipt lines and a printed total. Users review and edit every suggestion before saving.
- Each receipt line has a description, amount, and optional contributor. Add or remove lines, including tax, discount, and rounding adjustments.
- Compare the sum of the item lines with the printed bill total. Show the difference and a reconciled state when the difference is zero. A mismatch remains visible after saving so the user can correct it.
- Scanned images and scanned PDFs use the in-browser Rust/WASM OCR engine with an English model. OCR output is a draft for user review, not verified transaction data. Handwriting, low-quality scans, and non-English content may be inaccurate or unsupported; users can edit the output or enter line items manually.

### Spreadsheet import and Task Center

- The first tab retains the standard downloadable CSV/template aligned with the current grid, upload into that grid, and manual row entry. A saved Template Mapper optionally maps supported non-image source files (CSV, TXT, XLSX, PDF, DOCX) to existing grid fields; users review results before save.
- The second tab supports file upload or pasted tab-separated text, with only the chosen input visible and an explicit Submit to Task Center action. Submission is required; selection/typing alone does not start processing.
- Configuration stores reusable custom templates. Users can paste tab-separated headers, edit them, add columns, and save multiple templates. The second-tab parser compares incoming headers to configured templates. A match determines dynamic spreadsheet columns and populated values; without a match, processing stops with a clear message.
- The second-tab result is displayed in the spreadsheet control. It does not silently commit Finance records; users review and use the existing save flow.
- Task Center tracks submission and status. Current parsing is browser-side; navigation/reload may interrupt it. Durable background processing requires a server-side worker and persistence, so the UI and UAT must not claim guaranteed completion after closing/reloading until that exists.
## 2. User experience

- The contributor board appears before the entry form and ledger so users can create people before sorting records.
- Native drag-and-drop is the primary desktop interaction. Record checkboxes support multi-select; bill rows are individually draggable.
- Touch-friendly assignment buttons provide an alternative on browsers where native drag-and-drop is difficult.
- Drag targets include active contributors and Unassigned. Archived contributors are visible in a separate restore area, not active drop targets.
- The receipt editor distinguishes calculated line total from the bill's printed total. A mismatch never silently changes line amounts.
- Layout reflows for small screens; totals and contributor cards remain visible and legible.

## 3. Data and technical design

### Stored records

- `FinanceRecord` remains the monthly transaction entity and retains its existing `Id`, date, type, category, merchant, reference, source, amount, notes, and pasted source text.
- `FinanceRecord.BillPrintedTotal` stores the amount printed on a receipt when provided.
- `FinanceRecord.BillItems` stores editable receipt line descriptions and amounts, including an optional contributor assignment.
- `FinanceRecord.Contributions` stores contributor allocations for non-itemized income/expense records. A record can be assigned in full, split evenly across active contributors with exact cent distribution, or given custom partial shares; any remainder stays unassigned.
- `FinanceContributor` stores a stable ID, name, display color, and archived state.
- Historic records that predate these fields deserialize with empty bill items and allocations and appear as unassigned. No rewrite of existing transactions is required.

### Data Source locations

- Contributor definitions: `UserData/Configuration/finance-contributors.yaml`.
- Financial-year configuration: `UserData/Configuration/financial-year.yaml`.
- Transactions: `UserData/YYYY-MM/finance-records.yaml`.
- All are governed by the existing **Income and expenditure** Data Source feature switch. The switch's visible display name and persisted key are not changed.

### Browser behavior

- Drag start stores an ID in the browser's native `DataTransfer` payload to support browser drag behavior. Blazor holds the active drop context and persists the allocation through the existing Data Source service.
- `PersonalRecordsService.ParseFinanceBillItems` uses a bounded, heuristic trailing-price parser for extracted/pasted text. Image/scanned-document recognition uses the separate Rust/WASM OCR module in the browser. Both outputs are suggestions: users must verify every line and total before saving; neither is an accounting authority.
- `TryParseFinanceBillTotal` recognizes common total labels. Users can edit the printed total if the source layout differs.
- CSV includes optional columns for printed total, bill item data, and contribution allocation data. Older templates remain importable because these columns are optional.
- Text-based files use browser-side text extraction. Images and scanned PDFs use the app's Rust/WASM OCR runtime; English recognition models are fetched from the configured static model source on first use and cached in the browser. No Python installation or separately deployed OCR service is required. Model/runtime asset availability is required for first use, and offline OCR depends on the browser cache being available.

## 4. Totals and reconciliation rules

- Monthly income is the sum of records whose type is Income; expenditure is the sum of other transaction types; monthly balance is income minus expenditure.
- A non-itemized record is attributed from its contribution allocation(s). Dragging assigns the whole record to one contributor; moving it to Unassigned clears that record's allocation. The split editor can create equal or custom partial shares. Shares cannot be negative or exceed the transaction amount; an unallocated remainder is included in Unassigned.
- When an itemized bill exists, contributor amounts come from assigned bill lines. Dragging the bill assigns all item lines to that contributor; individual line drags then refine the split.
- Unassigned equals the non-negative portion of each transaction amount not yet attributed. A bill's reconciliation difference is shown separately as itemized total minus printed total.
- Reassigning never modifies the original transaction amount. Editing bill lines or the printed total requires saving the bill details.

## 5. OCR and reconciliation acceptance

- OCR is the primary recognition path for supported scanned images/PDFs in Finance and Medical. English is the committed initial language scope, not a fallback mode; Python/EasyOCR installation or a separate service is not required.
- Keep OCR review separate from persistence. Users can correct, remove, or cancel parsed suggestions before they save a transaction. Compare bill item totals with the printed total and retain a visible reconciliation difference until corrected.
- Evaluate a ground-truth corpus of at least 20 clean printed English receipt/report samples. For this clean-print corpus, require character error rate at or below 5%; dates, printed totals, and reported medical values/units must match exactly or be visibly identified for correction before save. Any silently wrong critical field is a release-blocking failure. Report faint, skewed, phone-photo, multi-page, handwritten, and non-English samples separately; do not use difficult samples to obscure clean-print accuracy.
- Record per-sample character accuracy, critical-field errors, model/runtime version, browser, and whether models were cached. A non-empty OCR result is not acceptance evidence.
- Verify first-use model loading and caching, repeat recognition, cached offline behavior, clear-cache/offline failure, and Rust/WASM/model asset loading from the deployed GitHub Pages base path. OCR must not require Python or a separate server deployment.

## 6. Known boundaries for UAT

- OCR may misread photographed, faint, skewed, handwritten, or non-English content. Test OCR against known source values and require user review; do not treat its output as verified.
- Receipt line parsing is heuristic and must be confirmed against the source bill.
- Native drag-and-drop and touch fallback depend on browser behavior. Verify desktop drag, multi-select, and touch assignment on target devices.
- The UI is a household organizer and reconciliation aid, not a formal accounting, tax, or audit system.

## 7. UAT cases

Use Finance cases F09–F16 and OCR cases M01–M06 in `ProfessionalHub-Manual-UAT-Checklist-2026-11-24-0905.md`. They are grouped into session 4 and cover contributor persistence, single/bulk allocation, custom/equal shares, bill review/reconciliation, ground-truth OCR quality, review-before-save, model caching/offline behavior, and static deployment. Medical OCR is separately exercised by G05 and M01–M06.

