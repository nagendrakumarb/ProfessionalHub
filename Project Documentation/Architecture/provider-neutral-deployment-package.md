# Provider-neutral deployment package

## Purpose

The `completion/professionalhub-final` verification workflow builds the ProfessionalHub Blazor WebAssembly application into a static deployment package after the browser checks, application builds, and enabled test projects pass.

The package is uploaded as a GitHub Actions artifact named:

`professionalhub-webapp-<source-commit>`

It contains:

- `wwwroot/` — the published static WebAssembly site and its runtime assets.
- `deployment-manifest.json` — source revision, workflow run, build configuration, artifact kind, creation time, and deployment state.

## Deployment state is explicit

The manifest initially records:

`artifact-ready-not-deployed`

This is intentional. A successful build or artifact upload is not a hosting deployment. It must not be represented as a live website update.

## Provider boundary

- The artifact is host-neutral static site output.
- A hosting adapter or provider-specific pipeline must consume the artifact to deploy it.
- Creator's GitHub and Azure DevOps exam repository adapters publish exam content; they do not, by themselves, deploy the ProfessionalHub website.
- The existing production publishing job remains separate and is still restricted to its configured production branch and publisher repository.
- No hosting credentials or deployment tokens are included in the artifact manifest.

## Acceptance criteria

1. The web application publishes in Release configuration.
2. Required active RustO OCR assets are present and non-empty.
3. The removed alternate OCR worker is not referenced.
4. The manifest identifies the exact source commit and workflow run.
5. The artifact is uploaded only after the verification job reaches the packaging steps.
6. Artifact readiness is never described as a completed hosting deployment.
