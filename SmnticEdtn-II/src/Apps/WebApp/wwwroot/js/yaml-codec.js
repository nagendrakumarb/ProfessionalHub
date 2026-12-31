// Small YAML 1.2 data codec for Professional Hub's JSON-shaped feature records.
// The app emits block mappings/sequences and JSON-quoted strings; JSON is used only
// as the Blazor interop wire format, while files on disk are YAML.
window.professionalHub = window.professionalHub || {};
window.professionalHub.yaml = (() => {
    const isScalar = value => value === null || typeof value !== "object";
    const isInline = value => isScalar(value) || (Array.isArray(value) && value.length === 0) ||
        (!!value && typeof value === "object" && !Array.isArray(value) && Object.keys(value).length === 0);
    const scalar = value => {
        if (value === null) return "null";
        if (Array.isArray(value) && value.length === 0) return "[]";
        if (value && typeof value === "object" && !Array.isArray(value) && Object.keys(value).length === 0) return "{}";
        if (typeof value === "string") return JSON.stringify(value);
        if (typeof value === "number" && !Number.isFinite(value)) return JSON.stringify(String(value));
        return String(value);
    };
    const keyText = key => JSON.stringify(String(key));

    function stringify(value, indent = 0) {
        const pad = " ".repeat(indent);
        if (Array.isArray(value)) {
            if (!value.length) return `${pad}[]`;
            return value.map(item => isInline(item)
                ? `${pad}- ${scalar(item)}`
                : `${pad}-\n${stringify(item, indent + 2)}`).join("\n");
        }
        if (value && typeof value === "object") {
            const entries = Object.entries(value);
            if (!entries.length) return `${pad}{}`;
            return entries.map(([key, item]) => isInline(item)
                ? `${pad}${keyText(key)}: ${scalar(item)}`
                : `${pad}${keyText(key)}:\n${stringify(item, indent + 2)}`).join("\n");
        }
        return `${pad}${scalar(value)}`;
    }

    function parseScalar(text) {
        const value = text.trim();
        if (value === "" || value === "null" || value === "~") return null;
        if (value === "true") return true;
        if (value === "false") return false;
        if (/^-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?$/.test(value)) return Number(value);
        if (value.startsWith('"')) {
            try { return JSON.parse(value); } catch { throw new Error("Invalid quoted YAML string."); }
        }
        if (value.startsWith("'")) {
            if (!value.endsWith("'")) throw new Error("Invalid quoted YAML string.");
            return value.slice(1, -1).replace(/''/g, "'");
        }
        if (value === "[]") return [];
        if (value === "{}") return {};
        return value.replace(/\s+#.*$/, "").trim();
    }

    function keyValue(text) {
        let quoted = false, single = false, escaped = false;
        for (let i = 0; i < text.length; i++) {
            const ch = text[i];
            if (escaped) { escaped = false; continue; }
            if (quoted && ch === "\\") { escaped = true; continue; }
            if (!single && ch === '"') quoted = !quoted;
            else if (!quoted && ch === "'") single = !single;
            else if (!quoted && !single && ch === ":")
                return [parseScalar(text.slice(0, i)), text.slice(i + 1).trim()];
        }
        throw new Error("Invalid YAML mapping entry.");
    }

    function parse(text) {
        if (typeof text !== "string" || !text.trim()) return null;
        try { return JSON.parse(text); } catch { /* normal YAML follows */ }
        const lines = text.replace(/^\uFEFF/, "").replace(/\r/g, "").split("\n")
            .map(raw => ({ indent: raw.match(/^ */)[0].length, text: raw.trim() }))
            .filter(line => line.text && !line.text.startsWith("#") && line.text !== "---" && line.text !== "...");
        let index = 0;

        function parseMap(indent, firstText = null) {
            const result = {};
            const consume = textLine => {
                const [key, tail] = keyValue(textLine);
                if (typeof key !== "string" && typeof key !== "number") throw new Error("YAML mapping keys must be strings.");
                if (tail) result[String(key)] = parseScalar(tail);
                else if (index < lines.length
                    && (lines[index].indent > indent
                        || (lines[index].indent === indent && (lines[index].text === "-" || lines[index].text.startsWith("- ")))))
                    // YamlDotNet emits block sequences without an extra indentation level:
                    //   sections:
                    //   - title: ...
                    result[String(key)] = parseBlock(lines[index].indent);
                else result[String(key)] = null;
            };
            if (firstText !== null) consume(firstText);
            while (index < lines.length && lines[index].indent === indent && !lines[index].text.startsWith("-")) consume(lines[index++].text);
            return result;
        }

        function parseSequence(indent) {
            const result = [];
            while (index < lines.length && lines[index].indent === indent && lines[index].text.startsWith("-")) {
                const rest = lines[index++].text.slice(1).trim();
                if (!rest) {
                    result.push(index < lines.length && lines[index].indent > indent ? parseBlock(lines[index].indent) : null);
                } else if (/^(?:\"|[^:]+):(?:\s|$)/.test(rest)) {
                    result.push(parseMap(indent + 2, rest));
                } else result.push(parseScalar(rest));
            }
            return result;
        }

        function parseBlock(indent) {
            if (index >= lines.length) return null;
            if (lines[index].text === "[]" || lines[index].text === "{}") return parseScalar(lines[index++].text);
            return lines[index].text.startsWith("-") ? parseSequence(indent) : parseMap(indent);
        }

        if (!lines.length) return null;
        const value = parseBlock(lines[0].indent);
        if (index !== lines.length) throw new Error("Unsupported YAML structure in saved data.");
        return value;
    }

    return {
        parse,
        stringify,
        toJson(text) { return JSON.stringify(parse(text)); },
        fromJson(text) { return stringify(JSON.parse(text)) + "\n"; }
    };
})();
