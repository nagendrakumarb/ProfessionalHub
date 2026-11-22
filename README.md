# Professional Hub

Professional Hub (`professionalhub.co.in`) is a **browser-only career toolkit**. Everything runs inside the visitor's browser as Blazor WebAssembly and is served as static files from GitHub Pages. There is **no backend, no API, no queue and no server-side secret**.

It combines three things that share one sign-in and one set of local storage:

1. **Resume tools** – ATS-compatibility check, job match against a job description, safe DOCX corrections and templates.
2. **Job search and tracking** – a published job catalogue plus free public feeds, and a local "applied jobs" ledger and dashboard.
3. **Open Exam Suite (web)** – practise or take exams in the browser, keep results, and request a certificate by emailing a password-protected result file.

A Windows **Creator** app is the owner's admin console: it edits exams and publishes them (and a few site settings) to the repository.

> Paths in this document are relative to the **`src`** folder of the repository (Creator's default publish folder is `src/Apps/WebApp/wwwroot/exams`). The licence and the GitHub Pages deployment workflow live at the repository root and are not part of the source archive this README was checked against.

---

## How it fits together

```mermaid
flowchart LR
    Owner["Owner (Windows)"] -->|"Creator: publish exams, sign-in client ID, resume-panel switches"| Repo[("GitHub repository")]
    Owner -->|"JobCatalogBuilder + job-providers.json (keys stay on this PC)"| Repo
    Repo -->|"GitHub Pages deploy"| Site["professionalhub.co.in (static files)"]
    Visitor["Visitor's browser"] -->|"downloads the site once"| Site
    Visitor -->|"all analysis, scoring, storage happen locally"| Visitor
    Visitor -. "optional" .-> Google["Google sign-in"]
    Visitor -. "optional" .-> Feeds["Public job feeds / page reader"]
    Visitor -->|"Email result: own mail app, password-protected file"| Owner
```

Key rules that follow from this design:

- **Secrets never ship.** The site is public, so API keys are never put in `appsettings.json` or any file under `wwwroot`. Provider keys live only in `Apps/WebApp/job-providers.json` on the owner's machine (git-ignored) and are used by `JobCatalogBuilder`, which publishes only the resulting `jobs.json`.
- **Visitors cannot administer.** Adding, duplicating or removing exams, and switching optional resume panels, are owner actions done in Creator and deployed with the site.
- **User data stays on the device** (IndexedDB, local storage, an optional mapped folder). The only thing that leaves the browser is what a user chooses to email.

---

## Repository map

| Folder | What it is | Target |
|---|---|---|
| `Apps/WebApp` | **The website.** Blazor WebAssembly app deployed to GitHub Pages (`ProfessionalHub.csproj`). | net10.0 |
| `Apps/Creator` | **Owner admin console** (Avalonia, Windows). Builds `.oef` exams and publishes to GitHub. | net10.0 |
| `Apps/Simulator` | Desktop exam simulator (Avalonia). Independent of the website. | net10.0 |
| `Dependencies/ProfessionalHub/ProfessionalHub.Core` | Shared, browser-safe resume logic (improvement, integrity, similarity, text sanitising). | net9.0 |
| `Dependencies/ProfessionalHub/ProfessionalHub.AI.PortableRuntime` | Browser-safe reader for approved AI package files (JSON/ONNX contracts). | net9.0 |
| `Dependencies/ProfessionalHub/JobCatalogBuilder` | Console tool that reads `job-providers.json` and writes `wwwroot/data/jobs.json`. | net9.0 |
| `Dependencies/ProfessionalHub/ProfessionalHub.AI.Contracts` | Request/response contracts for the local AI workers. | net9.0 |
| `Dependencies/ProfessionalHub/ProfessionalHub.AI.Orchestrator` | Routes local AI tasks to workers and approves outputs. | net9.0 |
| `Dependencies/ProfessionalHub/ProfessionalHub.DotNetAI.Worker` | .NET worker for rules and safe DOCX edits. | net9.0 |
| `Dependencies/ProfessionalHub/ProfessionalHub.MLNet.Worker` | ML.NET training/evaluation worker. | net9.0 |
| `Dependencies/ProfessionalHub/AI.Worker` | Optional Python worker (`server.py`, `requirements.txt`). | Python |
| `Dependencies/OpenExam/*` | Open Exam Suite libraries: `Core`, `ExamIO`, `Storage`, `Logging`, `Creator.Engine`, `Simulator.Engine`, `Shared.Avalonia`. See [its README](src/Dependencies/OpenExam/README.md). | net10.0 |
| `Dependencies/OmniFlow/MAF.Agents` | Microsoft Agent Framework / Ollama agent foundation. **Not used by the website, Creator or Simulator.** | net11.0 |

What each app actually references:

- **WebApp** → `ProfessionalHub.Core`, `ProfessionalHub.AI.PortableRuntime`, `OpenExam/Core`, `OpenExam/ExamIO`
- **Creator** → `OpenExam/{Core, ExamIO, Logging, Storage, Creator.Engine, Shared.Avalonia}`
- **Simulator** → `OpenExam/{Core, ExamIO, Logging, Storage, Simulator.Engine, Shared.Avalonia}`

Only `Apps/WebApp` is deployed. Everything else runs on the owner's computer.

---

## What exists today

### Website (`Apps/WebApp`)

| Area | Status | Notes |
|---|---|---|
| Resume upload and parsing (PDF, DOCX) | ✅ | Local only. Scanned PDFs need OCR and are **not** supported. English resumes only. |
| ATS compatibility check | ✅ (basic) | Scores contact data, sections, length, impact, language and skills. See *Known gaps*. |
| Job match against a job description | ✅ (basic) | Skill/term overlap, missing terms, truthful-evidence prompts. |
| DOCX corrections, templates, uploaded-template conversion | ✅ | Never invents facts; every change is reviewed by the user. |
| Optional panels: correction options, job-match improvements | ✅ | **Off by default**; switched site-wide from Creator via `appsettings.json`. |
| Job search | ✅ | Published catalogue (`wwwroot/data/jobs.json`), free feeds (Remote OK, Remotive, We Work Remotely), URL import. Credential-based providers (TheirStack, SerpApi, Apify, RapidAPI, Parse.bot) are configured by the owner and reach visitors through the catalogue; there is no per-visitor key form. |
| Applied-jobs ledger and Dashboard | ✅ | Stored in IndexedDB and an optional mapped folder (Chrome/Edge). |
| Google sign-in with remembered session | ✅ | Identity kept in local storage, 30-day sliding expiry. Microsoft sign-in was removed. |
| Open Exam Suite (web) | ✅ | Library synced from `wwwroot/exams/index.json`; tabs: Candidate profile → Exam library → Results & certificates. |
| Practice vs exam mode | ✅ | Practice is configurable; exam mode uses fixed conditions, unpausable timer, *End exam* at any time. |
| Certificates | ⚠️ Basic | Printable page only. A premium downloadable PDF is planned. |
| Result file emailed to the organiser | ✅ | Password-protected file; opens the user's own mail app. |
| Static pages | ✅ | About, Support, Privacy, Terms of Service, Cookie Policy, Disclaimer, Exam & Certificate Policy, three guides. |
| Offline PWA | ✅ | Service worker caches site files. |

### Admin console (`Apps/Creator`)

| Task | Status |
|---|---|
| Create / edit `.oef` exams | ✅ |
| Publish an exam to the site repository (GitHub Contents API) | ✅ |
| List, duplicate and remove published exams | ✅ |
| Publish the public Google sign-in client ID | ✅ |
| Publish resume-panel switches to `appsettings.json` | ✅ |
| Edit job-provider keys (saved only to `job-providers.json` on this PC) | ✅ |
| Clear the shared job snapshot | ✅ |
| Issue premium certificates from a received result file | ❌ not built |

---

## What does *not* exist (yet)

- **No backend of any kind.** Nothing runs server-side; features that would need one are out of scope.
- **AI/ML features.** `wwwroot/ai-packages/manifest.json` lists no packages. The workers, orchestrator and the 16-item plan in `Apps/WebApp/wwwroot/docs/AI-IMPLEMENTATION-GUIDE.md` are scaffolding; the website does not call any model today.
- **Premium certificate PDF** and **Print/Save-as-PDF for ATS and Job-match results.**
- **Spell-check dictionary, DOCX table/text-box/header/photo inspection, benchmark percentiles** (see below).
- **Automated tests and CI** are not part of this source archive.

### Known gaps and issues

- ATS scoring matches section names by substring, so "Structure" is almost always full marks; tables, text boxes, headers, columns and photos in DOCX are not inspected; mixed date formats are not flagged; long sentences are hidden by an average; the metric counter counts years and other numbers as achievements; the skill lists use substring matching and few soft skills.
- Job match extracts few requirement terms and ignores job title, seniority and degree; imported job HTML can leak into suggested wording.
- `Apps/WebApp/Pages/Counter.razor`, `Weather.razor` and `wwwroot/sample-data/weather.json` are leftover Blazor template files and can be deleted.
- `wwwroot/exams/index.json` lists `C#.oef`, but only `Dp-420.oef` is in the folder; the site skips missing files.
- ATS scoring lives in `Apps/WebApp/Services` while `ProfessionalHub.Core` holds only the improvement logic; the Core README implies more has moved there.
- Target frameworks are mixed (net9.0, net10.0, net11.0). There is no solution file in this archive.
- `Parse.bot` in `job-providers.template.json` needs a real scraper id before it can run.

---

## Run it locally

Requires the **.NET 10 SDK**. Building `Dependencies/OmniFlow/MAF.Agents` additionally needs a .NET 11 preview SDK; the website does not.

```powershell
# Website  ->  https://localhost:7001
dotnet run --project Apps/WebApp/ProfessionalHub.csproj

# Owner admin console (Windows)
dotnet run --project Apps/Creator/Creator.csproj

# Desktop simulator
dotnet run --project Apps/Simulator/Simulator.csproj

# Rebuild the job catalogue (run from this folder; reads Apps/WebApp/job-providers.json)
dotnet run --project Dependencies/ProfessionalHub/JobCatalogBuilder
```

Without `job-providers.json` the builder leaves the checked-in empty catalogue untouched.

---

## Operating the site (owner workflow)

1. **Exams** – open Creator → *File → Publish to GitHub...*. Publishing copies the `.oef` into `Apps/WebApp/wwwroot/exams` and lists it in `index.json`. Duplicate/remove published exams in *File → Website & sign-in settings... → Published exams*.
2. **Sign-in** – *Website & sign-in settings* → paste the public **Google web client ID** → *Publish sign-in setup*. Never enter a client secret.
3. **Resume panels** – *Resume tools (all visitors)* → tick the panels → *Publish resume settings*.
4. **Job providers** – *Job providers (owner only)* → choose the local repository folder → *Load providers* → enter keys → *Save on this PC*. Then run `JobCatalogBuilder` and commit only `jobs.json`.
5. **Deploy** – the repository's GitHub Pages workflow publishes the site when the watched branch changes. Visitors pick up changes on their next visit (service worker refresh).

Make sure `.gitignore` contains `Apps/WebApp/job-providers.json`.

### Configuration reference (`Apps/WebApp/wwwroot/appsettings.json`)

| Key | Meaning |
|---|---|
| `Authentication:Google:ClientId` | Public Google web client ID (no secret). |
| `ResultSubmission:RecipientEmail` | Where *Email result* addresses the organiser's mail. |
| `ResumeSettings:ShowCorrectionOptionsPanel` | Show the correction-options panel (default `false`). |
| `ResumeSettings:ShowJobMatchImprovementsPanel` | Show the job-match improvement panel (default `false`). |
| `JobSearch:PublicProviders` | Free public job feeds shown to everyone. |

---

## Privacy and security rules

- Never commit real resumes, API keys, `job-providers.json`, raw private datasets, virtual environments or unapproved models.
- The site stores data in the visitor's browser only: IndexedDB (exam data is encrypted with a browser-generated key), local storage (remembered sign-in), session storage, cache storage. See `wwwroot/cookies.html` and `wwwroot/privacy.html`.
- A signed-in local profile is a convenience, not a trusted server session.
- Details: [`Apps/WebApp/V2-SETUP-AND-SECURITY.md`](src/Apps/WebApp/V2-SETUP-AND-SECURITY.md).

---

## Credits and licence

The exam format, simulator and creator are built on **Open Exam Suite** by [bolorundurowb](https://github.com/bolorundurowb/Open-Exam-Suite), licensed under **GPLv3**. The licence and attribution must stay with any distribution of this code. The web simulator, owner publishing flow and resume tools are specific to Professional Hub.
