[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$webRoot = $PSScriptRoot
$tarball = Join-Path $webRoot 'tools\rustors-web-0.4.1.tgz'
$packageVersion = '0.4.1'
$scriptVersion = '20261130-24'
$outputDirectory = Join-Path $webRoot 'wwwroot\js\rusto'
$buildDirectory = Join-Path ([System.IO.Path]::GetTempPath()) 'professionalhub-rusto-web-build'

if (-not (Test-Path -LiteralPath $tarball)) {
    throw "RustO package archive not found: $tarball"
}

Write-Host 'Preparing a temporary build environment for @rustors/web...' -ForegroundColor Cyan
if (Test-Path -LiteralPath $buildDirectory) {
    Remove-Item -LiteralPath $buildDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $buildDirectory -Force | Out-Null

Push-Location $buildDirectory
try {
    npm init --yes --silent
    if ($LASTEXITCODE -ne 0) { throw 'npm init failed.' }

    npm install --no-save --no-package-lock --ignore-scripts $tarball 'esbuild@0.25.0'
    if ($LASTEXITCODE -ne 0) { throw 'Could not install the local RustO archive and esbuild. Check npm registry access and retry this build script.' }

    $packageDirectory = Join-Path $buildDirectory 'node_modules\@rustors\web'
    $esbuild = Join-Path $buildDirectory 'node_modules\.bin\esbuild.cmd'
    $wasmSource = Join-Path $packageDirectory 'dist\wasm\rusto_nn_bg.wasm'
    $mainEntry = Join-Path $packageDirectory 'dist\index.js'
    $workerEntry = Join-Path $packageDirectory 'dist\worker\ocrWorker.js'

    foreach ($required in @($esbuild, $wasmSource, $mainEntry, $workerEntry)) {
        if (-not (Test-Path -LiteralPath $required)) { throw "Required RustO build input is missing: $required" }
    }

    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    & $esbuild $mainEntry --bundle --platform=browser --format=esm --target=es2022 --legal-comments=none "--outfile=$(Join-Path $outputDirectory 'rusto-web.js')"
    if ($LASTEXITCODE -ne 0) { throw 'Could not bundle the RustO browser runtime.' }

    & $esbuild $workerEntry --bundle --platform=browser --format=esm --target=es2022 --legal-comments=none "--outfile=$(Join-Path $outputDirectory 'rusto-worker.js')"
    if ($LASTEXITCODE -ne 0) { throw 'Could not bundle the RustO OCR worker.' }

    Copy-Item -LiteralPath $wasmSource -Destination (Join-Path $outputDirectory 'rusto_nn_bg.wasm') -Force
}
finally {
    Pop-Location
}

# Ensure browsers do not reuse the previous CDN-based ProfessionalHub script.
$indexPath = Join-Path $webRoot 'wwwroot\index.html'
if (Test-Path -LiteralPath $indexPath) {
    $html = Get-Content -LiteralPath $indexPath -Raw
    $updated = [regex]::Replace($html, 'professionalhub\.js\?v=[^"''\s>]+', "professionalhub.js?v=$scriptVersion")
    if ($updated -ne $html) {
        Set-Content -LiteralPath $indexPath -Value $updated -Encoding utf8 -NoNewline
        Write-Host "Updated ProfessionalHub script cache version to $scriptVersion."
    }
    else {
        Write-Warning 'No professionalhub.js?v=... reference was found in wwwroot/index.html. Update its cache version manually after checking the script reference.'
    }
}
else {
    Write-Warning 'wwwroot/index.html was not found; update the ProfessionalHub script cache version manually.'
}

Write-Host 'RustO runtime and worker bundles are ready in wwwroot\js\rusto.' -ForegroundColor Green
Write-Host 'The OCR model files remain cached by the application from the configured Hugging Face model source.'
