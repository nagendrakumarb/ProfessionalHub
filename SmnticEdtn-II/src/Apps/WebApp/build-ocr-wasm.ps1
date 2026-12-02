
$ErrorActionPreference = 'Stop'

# ------------------------------------------------------------
# 1. Project paths and platform detection
# ------------------------------------------------------------

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$crateRoot = Join-Path $projectRoot 'OcrWasm'
$outputRoot = Join-Path $projectRoot 'wwwroot/ocr-wasm'
$modelRoot = Join-Path $outputRoot 'models'

$wasmTarget = 'wasm32-unknown-unknown'
$toolVersion = '0.2.100'

$isWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
    [System.Runtime.InteropServices.OSPlatform]::Windows
)

Write-Host "Professional Hub OCR build"
Write-Host "Operating system: $(if ($isWindows) { 'Windows' } else { 'Linux/macOS' })"
Write-Host "Project root: $projectRoot"

# ------------------------------------------------------------
# 2. Resolve Cargo installation directory
# ------------------------------------------------------------

if ($env:CARGO_HOME) {
    $cargoHome = $env:CARGO_HOME
}
elseif ($env:USERPROFILE) {
    $cargoHome = Join-Path $env:USERPROFILE '.cargo'
}
elseif ($env:HOME) {
    $cargoHome = Join-Path $env:HOME '.cargo'
}
else {
    throw 'Unable to determine Cargo home directory.'
}

$cargoBin = Join-Path $cargoHome 'bin'

if (Test-Path -LiteralPath $cargoBin) {
    $pathSeparator = [System.IO.Path]::PathSeparator
    $env:PATH = "$cargoBin$pathSeparator$env:PATH"
}

Write-Host "Cargo home: $cargoHome"

# ------------------------------------------------------------
# 3. Configure Visual Studio environment on Windows only
# ------------------------------------------------------------

if ($isWindows) {

    $vswhere = Join-Path ${env:ProgramFiles(x86)} `
        'Microsoft Visual Studio/Installer/vswhere.exe'

    if (Test-Path -LiteralPath $vswhere) {

        $vsInstall = & $vswhere `
            -latest `
            -products '*' `
            -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 `
            -property installationPath

        if ($LASTEXITCODE -ne 0) {
            throw 'Unable to locate Visual Studio C++ build tools.'
        }

        if ($vsInstall) {

            $devCommand = Join-Path $vsInstall `
                'Common7/Tools/VsDevCmd.bat'

            if (Test-Path -LiteralPath $devCommand) {

                $devEnvironment = & $env:ComSpec /d /c `
                    "call `"$devCommand`" -no_logo >nul && set"

                foreach ($line in $devEnvironment) {

                    $separator = $line.IndexOf('=')

                    if ($separator -gt 0) {

                        [Environment]::SetEnvironmentVariable(
                            $line.Substring(0, $separator),
                            $line.Substring($separator + 1),
                            'Process'
                        )
                    }
                }
            }
        }
    }
}

# ------------------------------------------------------------
# 4. Verify Rust and Cargo
# ------------------------------------------------------------

if (-not (Get-Command cargo -ErrorAction SilentlyContinue)) {
    throw 'Rust and Cargo are required. Install the stable Rust toolchain.'
}

if (-not (Get-Command rustup -ErrorAction SilentlyContinue)) {
    throw 'rustup is required to configure the WebAssembly target.'
}

cargo --version

if ($LASTEXITCODE -ne 0) {
    throw 'Cargo verification failed.'
}

# ------------------------------------------------------------
# 5. Locate or install pinned wasm-bindgen CLI
# ------------------------------------------------------------

$wasmBindgenCommand = Get-Command wasm-bindgen `
    -ErrorAction SilentlyContinue

$installWasmBindgen = $true

if ($wasmBindgenCommand) {

    $existingVersion = & $wasmBindgenCommand.Source --version

    if ($LASTEXITCODE -ne 0) {
        throw 'Unable to execute existing wasm-bindgen.'
    }

    if ($existingVersion -match "wasm-bindgen $([regex]::Escape($toolVersion))") {
        $installWasmBindgen = $false
    }
}

if ($installWasmBindgen) {

    Write-Host "Installing wasm-bindgen-cli $toolVersion..."

    cargo install wasm-bindgen-cli `
        --version $toolVersion `
        --locked `
        --force

    if ($LASTEXITCODE -ne 0) {
        throw "Failed to install wasm-bindgen-cli $toolVersion."
    }
}

# Refresh command lookup after installation
$wasmBindgenCommand = Get-Command wasm-bindgen `
    -ErrorAction SilentlyContinue

if (-not $wasmBindgenCommand) {
    throw 'wasm-bindgen executable was not found after installation.'
}

$wasmBindgen = $wasmBindgenCommand.Source

$installedVersion = & $wasmBindgen --version

if ($LASTEXITCODE -ne 0) {
    throw 'wasm-bindgen version verification failed.'
}

if ($installedVersion -notmatch "wasm-bindgen $([regex]::Escape($toolVersion))") {
    throw "Expected wasm-bindgen $toolVersion but found: $installedVersion"
}

Write-Host "Using $installedVersion"

# ------------------------------------------------------------
# 6. Install WebAssembly target
# ------------------------------------------------------------

rustup target add $wasmTarget

if ($LASTEXITCODE -ne 0) {
    throw "Failed to install Rust target $wasmTarget."
}

# ------------------------------------------------------------
# 7. Build Rust OCR WebAssembly module
# ------------------------------------------------------------

$cargoManifest = Join-Path $crateRoot 'Cargo.toml'

if (-not (Test-Path -LiteralPath $cargoManifest)) {
    throw "Rust Cargo manifest not found: $cargoManifest"
}

Write-Host 'Building Professional Hub OCR WebAssembly...'

cargo build `
    --manifest-path $cargoManifest `
    --target $wasmTarget `
    --release

if ($LASTEXITCODE -ne 0) {
    throw 'Rust WebAssembly compilation failed.'
}

# ------------------------------------------------------------
# 8. Generate JavaScript WebAssembly bindings
# ------------------------------------------------------------

New-Item -ItemType Directory `
    -Force `
    -Path $outputRoot | Out-Null

$wasmFile = Join-Path $crateRoot `
    'target/wasm32-unknown-unknown/release/professionalhub_ocr_wasm.wasm'

if (-not (Test-Path -LiteralPath $wasmFile)) {
    throw "Compiled WebAssembly file not found: $wasmFile"
}

Write-Host 'Generating WebAssembly JavaScript bindings...'

& $wasmBindgen $wasmFile `
    --target web `
    --out-dir $outputRoot `
    --out-name ocr_wasm

if ($LASTEXITCODE -ne 0) {
    throw 'wasm-bindgen failed to generate JavaScript bindings.'
}

# ------------------------------------------------------------
# 9. Download and verify ONNX OCR models
# ------------------------------------------------------------

New-Item -ItemType Directory `
    -Force `
    -Path $modelRoot | Out-Null

$models = @(
    @{
        Name = 'text-detection.onnx'
        Sha256 = 'a917b23dbd9524b465df7e922641b3ff2981623df4ded5a0234004ef2fee7cfe'
    },
    @{
        Name = 'text-recognition.onnx'
        Sha256 = '86c145c2edb96c8caed5b1ebb8f44d706408922211451c309c625157dd6061c5'
    }
)

foreach ($model in $models) {

    $destination = Join-Path $modelRoot $model.Name
    $temporary = "$destination.download"

    Write-Host "Checking OCR model: $($model.Name)"

    if (Test-Path -LiteralPath $destination) {

        $existingHash = (
            Get-FileHash -LiteralPath $destination -Algorithm SHA256
        ).Hash.ToLowerInvariant()

        if ($existingHash -eq $model.Sha256) {
            Write-Host "Model already verified: $($model.Name)"
            continue
        }

        Write-Warning "Existing model checksum is invalid. Downloading again."

        Remove-Item -LiteralPath $destination -Force
    }

    $modelUrl = "https://ocrs-models.s3-accelerate.amazonaws.com/$($model.Name)"

    try {

        Write-Host "Downloading $($model.Name)..."

        Invoke-WebRequest `
            -Uri $modelUrl `
            -OutFile $temporary

        $downloadedHash = (
            Get-FileHash -LiteralPath $temporary -Algorithm SHA256
        ).Hash.ToLowerInvariant()

        if ($downloadedHash -ne $model.Sha256) {
            throw "OCR model integrity check failed for $($model.Name)."
        }

        Move-Item `
            -LiteralPath $temporary `
            -Destination $destination `
            -Force

        Write-Host "Verified and installed: $($model.Name)"
    }
    finally {

        if (Test-Path -LiteralPath $temporary) {
            Remove-Item -LiteralPath $temporary -Force
        }
    }
}

# ------------------------------------------------------------
# 10. Final verification
# ------------------------------------------------------------

$generatedWasm = Join-Path $outputRoot 'ocr_wasm_bg.wasm'
$generatedJs = Join-Path $outputRoot 'ocr_wasm.js'

if (-not (Test-Path -LiteralPath $generatedWasm)) {
    throw "Generated WebAssembly binding not found: $generatedWasm"
}

if (-not (Test-Path -LiteralPath $generatedJs)) {
    throw "Generated JavaScript binding not found: $generatedJs"
}

foreach ($model in $models) {

    $modelFile = Join-Path $modelRoot $model.Name

    if (-not (Test-Path -LiteralPath $modelFile)) {
        throw "Required OCR model is missing: $($model.Name)"
    }

    $actualHash = (
        Get-FileHash -LiteralPath $modelFile -Algorithm SHA256
    ).Hash.ToLowerInvariant()

    if ($actualHash -ne $model.Sha256) {
        throw "Final OCR model verification failed: $($model.Name)"
    }
}

Write-Host ''
Write-Host '============================================'
Write-Host 'Professional Hub OCR build completed!'
Write-Host "WebAssembly: $generatedWasm"
Write-Host "JavaScript:  $generatedJs"
Write-Host "OCR models:  $modelRoot"
Write-Host '============================================'
