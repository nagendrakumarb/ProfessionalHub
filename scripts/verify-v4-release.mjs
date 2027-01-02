import fs from "node:fs";
import path from "node:path";

const root = process.cwd();
const readJson = relative => JSON.parse(fs.readFileSync(path.join(root, relative), "utf8"));
const examsPath = "Apps/ProfessionalHub/wwwroot/exams";
const providersPath = "Apps/ProfessionalHub/wwwroot/providers";
const examManifest = readJson(path.join(examsPath, "index.json"));
const providerManifest = readJson(path.join(providersPath, "index.json"));

if (!Array.isArray(examManifest.exams))
  throw new Error("exams/index.json must contain an exams array.");
if (!Array.isArray(providerManifest.providers))
  throw new Error("providers/index.json must contain a providers array.");

const providers = new Map();
for (const provider of providerManifest.providers) {
  if (!provider?.id || providers.has(provider.id))
    throw new Error("Provider catalogue contains an empty or duplicate provider ID.");
  providers.set(provider.id, provider);
}

const seenFiles = new Set();
for (const entry of examManifest.exams) {
  const fileName = typeof entry === "string" ? entry : entry?.fileName ?? entry?.file;
  const providerId = typeof entry === "object" ? entry.providerId : null;
  if (!fileName || !fileName.toLowerCase().endsWith(".oef"))
    throw new Error("Every published exam entry must identify an OEF file.");
  if (seenFiles.has(fileName.toLowerCase()))
    throw new Error("Duplicate exam manifest entry: " + fileName);
  seenFiles.add(fileName.toLowerCase());

  const absolute = path.join(root, examsPath, fileName);
  if (!fs.existsSync(absolute) || !fs.statSync(absolute).isFile())
    throw new Error("Manifest points to a missing OEF file: " + fileName);
  if (!providerId)
    throw new Error("Published exam has no providerId: " + fileName);

  const provider = providers.get(providerId);
  if (!provider)
    throw new Error("Published exam references an unknown provider: " + fileName);
  if (provider.enabled !== true || provider.published !== true)
    throw new Error("Published exam references a disabled or unpublished provider: " + fileName);

  for (const field of ["minimumAdvanceSchedulingHours", "cancellationCutoffHours",
    "noShowGraceMinutes", "maximumReschedules", "timeLimit"]) {
    if (typeof entry[field] !== "undefined" &&
        (!Number.isInteger(entry[field]) || entry[field] < 0))
      throw new Error("Invalid " + field + " on " + fileName);
  }
}

const creatorProject = fs.readFileSync(path.join(root, "Apps/Exams/Creator.csproj"), "utf8");
if (/CSnakes|Python\.Runtime|python-requirements|docintel_bridge/i.test(creatorProject))
  throw new Error("The standalone Creator project contains a Python runtime dependency.");

const forbidden = [];
function walk(directory) {
  for (const item of fs.readdirSync(directory, { withFileTypes: true })) {
    const full = path.join(directory, item.name);
    if (item.isDirectory()) walk(full);
    else if (/\.(py|pyc|pyo)$/i.test(item.name) ||
      /^(python-requirements\.txt|docintel_bridge\.py)$/i.test(item.name))
      forbidden.push(path.relative(root, full));
  }
}
walk(path.join(root, "Apps/Exams"));
if (forbidden.length)
  throw new Error("Python-related files found in the standalone Creator: " + forbidden.join(", "));

console.log("V4 release verification passed.");
console.log("Published exams: " + seenFiles.size);
console.log("Published providers: " + providers.size);
console.log("Every exam has a real OEF asset and an enabled, published provider.");
console.log("Standalone Creator has no Python runtime or Python source files.");
