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

        // A text payload is required by browsers (notably Chromium/Edge) for a
        // native HTML drag operation to start reliably.
        const value = source.getAttribute('data-drag-value') ?? source.textContent?.trim() ?? '';
        event.dataTransfer?.setData('text/plain', value);
        if (event.dataTransfer) event.dataTransfer.effectAllowed = 'copy';
    };

    const onDragOver = event => {
        const cell = findSpreadsheetCell(event.target, container);
        if (!cell) return;

        event.preventDefault();
        if (event.dataTransfer) event.dataTransfer.dropEffect = 'copy';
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
        clearDropTargets();
        if (!coordinates) return;

        await dotnet.invokeMethodAsync('OnSpreadsheetCellDrop', coordinates.row, coordinates.column);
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
