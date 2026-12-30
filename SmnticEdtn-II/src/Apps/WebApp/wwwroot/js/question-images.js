const liveUrls = new Set();

export function createObjectUrl(sourceBytes, mimeType) {
    const bytes = sourceBytes instanceof Uint8Array ? sourceBytes : new Uint8Array(sourceBytes);
    const url = URL.createObjectURL(new Blob([bytes], { type: mimeType || "application/octet-stream" }));
    liveUrls.add(url);
    return url;
}

export function createObjectUrls(sources) {
    return sources.map(({ bytes: sourceBytes, mimeType }) => {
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
