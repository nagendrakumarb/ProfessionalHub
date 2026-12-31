const liveUrls = new Set();

export function createObjectUrl(sourceBytes, mimeType) {
    const bytes = sourceBytes instanceof Uint8Array ? sourceBytes : new Uint8Array(sourceBytes);
    const url = URL.createObjectURL(new Blob([bytes], { type: mimeType || "application/octet-stream" }));
    liveUrls.add(url);
    return url;
}

export function createObjectUrls(sources) {
    // Blazor JS interop normally supplies an array, but some runtime serialization
    // paths can surface a .NET collection as an array-like object (or a single item).
    // Normalize the boundary here so image preparation never fails on .map().
    let items;
    if (Array.isArray(sources)) items = sources;
    else if (sources == null) items = [];
    else if (typeof sources === "object" && Number.isSafeInteger(sources.length) && sources.length >= 0)
        items = Array.from(sources);
    else if (typeof sources === "object" && ("bytes" in sources || "Bytes" in sources))
        items = [sources];
    else if (typeof sources === "object")
        items = Object.keys(sources).filter(key => { const value = Number(key); return Number.isSafeInteger(value) && value >= 0 && String(value) === key; }).sort((a, b) => Number(a) - Number(b)).map(key => sources[key]);
    else throw new TypeError("Question image sources must be an array or array-like collection.");

    return items.map(item => {
        const sourceBytes = item?.bytes ?? item?.Bytes;
        const mimeType = item?.mimeType ?? item?.MimeType;
        if (sourceBytes == null) throw new TypeError("A question image is missing its byte data.");
        const bytes = sourceBytes instanceof Uint8Array ? sourceBytes : new Uint8Array(sourceBytes);
        const url = URL.createObjectURL(new Blob([bytes], { type: mimeType || "application/octet-stream" }));
        liveUrls.add(url);
        return url;
    });
}

export function revokeAllObjectUrls() {
    for (const url of liveUrls) URL.revokeObjectURL(url);
    liveUrls.clear();
}
