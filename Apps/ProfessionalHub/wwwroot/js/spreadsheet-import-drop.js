const registrations = new WeakMap();
const dragValueSelector = '.ph-import-value-text[draggable="true"]';
const spreadsheetCellSelector = '.rz-spreadsheet-cell[data-row][data-column]';

function findSpreadsheetCell(target, container) {
    const cell = target?.closest?.(spreadsheetCellSelector);
    return cell && container.contains(cell) ? cell : null;
}

function readCellCoordinates(cell) {
    if (!cell) return null;

    const row = Number.parseInt(cell.getAttribute('data-row'), 10);
    const column = Number.parseInt(cell.getAttribute('data-column'), 10);
    if (!Number.isInteger(row) || !Number.isInteger(column)) return null;

    return { row, column };
}

export function attach(container, dotnet) {
    if (!container || registrations.has(container)) return;

    // RadzenSpreadsheet uses virtualized DIV cells with data-row/data-column.
    // It does not render table cells or ARIA gridcell elements.
    const onDragStart = event => {
        const source = event.target?.closest?.(dragValueSelector);
        if (!source) return;

        // Carry stable identifiers, not an array index or a mutable component
        // reference. The source remains in the review collection until .NET confirms
        // that the spreadsheet model accepted the value.
        const itemId = source.getAttribute('data-source-item-id');
        const valueId = source.getAttribute('data-source-value-id');
        const value = source.getAttribute('data-drag-value') ?? source.textContent?.trim() ?? '';
        if (!itemId || !valueId || !event.dataTransfer) return;
        event.dataTransfer.setData('application/x-professionalhub-import-value', JSON.stringify({ itemId, valueId }));
        event.dataTransfer.setData('text/plain', value);
        event.dataTransfer.effectAllowed = 'move';
    };

    const onDragOver = event => {
        const cell = findSpreadsheetCell(event.target, container);
        if (!cell) return;

        event.preventDefault();
        if (event.dataTransfer) event.dataTransfer.dropEffect = 'move';
        cell.classList.add('ph-import-drop-target');
    };

    const clearDropTargets = () => {
        container.querySelectorAll('.ph-import-drop-target').forEach(cell => {
            cell.classList.remove('ph-import-drop-target');
        });
    };

    const onDragLeave = event => {
        const cell = findSpreadsheetCell(event.target, container);
        if (cell && !cell.contains(event.relatedTarget)) {
            cell.classList.remove('ph-import-drop-target');
        }
    };

    const onDrop = async event => {
        const cell = findSpreadsheetCell(event.target, container);
        if (!cell) return;

        event.preventDefault();
        event.stopPropagation();
        const coordinates = readCellCoordinates(cell);
        const rawPayload = event.dataTransfer?.getData('application/x-professionalhub-import-value') || '';
        clearDropTargets();
        if (!coordinates || !rawPayload) return;

        let source;
        try { source = JSON.parse(rawPayload); } catch { return; }
        if (!source?.itemId || !source?.valueId) return;
        const operationId = globalThis.crypto?.randomUUID?.() || `${Date.now()}-${Math.random().toString(16).slice(2)}`;
        try {
            await dotnet.invokeMethodAsync('OnSpreadsheetCellDrop', source.itemId, source.valueId, coordinates.row, coordinates.column, operationId);
        } catch (error) {
            window.professionalHub?.toast?.show?.('The spreadsheet could not complete this move. The source value remains available.', 'error');
            console.error('Spreadsheet import drop failed.', error);
        }
    };

    // Drag starts in the review panel (outside the spreadsheet container), so
    // listen at document level. Drop targeting remains scoped to this sheet.
    document.addEventListener('dragstart', onDragStart, true);
    container.addEventListener('dragover', onDragOver, true);
    container.addEventListener('dragleave', onDragLeave, true);
    container.addEventListener('drop', onDrop, true);
    container.addEventListener('dragend', clearDropTargets, true);

    registrations.set(container, { onDragStart, onDragOver, onDragLeave, onDrop, clearDropTargets });
}

export function detach(container) {
    const registered = container && registrations.get(container);
    if (!registered) return;

    document.removeEventListener('dragstart', registered.onDragStart, true);
    container.removeEventListener('dragover', registered.onDragOver, true);
    container.removeEventListener('dragleave', registered.onDragLeave, true);
    container.removeEventListener('drop', registered.onDrop, true);
    container.removeEventListener('dragend', registered.clearDropTargets, true);
    registered.clearDropTargets();
    registrations.delete(container);
}
