
$ErrorActionPreference = 'Stop'

# Resolve project directories.
$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$crateRoot = Join-Path $projectRoot 'OcrWasm'
$outputRoot = Join-Path $projectRoot 'wwwroot/ocr-wasm'
$modelRoot = Join-Path $outputRoot 'models'
$wasmTarget = 'wasm32-unknown-unknown'

# Detect the operating system without overwriting PowerShell's
# built-in read-only $IsWindows variable.
$isWindowsPlatform = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(
    [System.Runtime.InteropServices.OSPlatform]::Windows
)

# Resolve Cargo installation directory across operating systems.
$cargoHome = $env:CARGO_HOME

if ([string]::IsNullOrWhiteSpace($cargoHome)) {
    if ($isWindowsPlatform -and -not [string]::IsNullOrWhiteSpace($env:USERPROFILE)) {
        $cargoHome = Join-Path $env:USERPROFILE '.cargo'
    }
    elseif (-not [string]::IsNullOrWhiteSpace($env:HOME)) {
        $cargoHome = Join-Path $env:HOME '.cargo'
    }
    else {
        throw 'Could not determine the Cargo home directory.'
    }
}

$cargoBin = Join-Path $cargoHome 'bin'
if (Test-Path -LiteralPath $cargoBin) {
    $env:PATH = "$cargoBin$([IO.Path]::PathSeparator)$env:PATH"
}

# Set up Visual Studio's C++ environment on Windows when available.
if ($isWindowsPlatform) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'

    if (Test-Path -LiteralPath $vswhere) {
        $vsInstall = & $vswhere -latest -products '*' `
            -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 `
            -property installationPath

        if ($LASTEXITCODE -ne 0) {
            throw 'Could not locate the Visual Studio C++ build tools.'
        }

        if ($vsInstall) {
            $devCommand = Join-Path $vsInstall 'Common7/Tools/VsDevCmd.bat'

            if (Test-Path -LiteralPath $devCommand) {
                $devEnvironment = & $env:ComSpec /d /c "call `"$devCommand`" -no_logo >nul && set"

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

# Verify Rust and Cargo are installed.
if (-not (Get-Command cargo -ErrorAction SilentlyContinue)) {
    throw 'Rust and Cargo are required. Install the stable Rust toolchain, then rerun this script.'
}

if (-not (Get-Command rustup -ErrorAction SilentlyContinue)) {
    throw 'rustup is required. Install the stable Rust toolchain, then rerun this script.'
}

# Ensure the pinned wasm-bindgen CLI version is available.
$toolVersion = '0.2.100'
$wasmBindgenName = if ($isWindowsPlatform) { 'wasm-bindgen.exe' } else { 'wasm-bindgen' }
$wasmBindgenPath = Join-Path $cargoBin $wasmBindgenName

$installWasmBindgen = $true

if (Test-Path -LiteralPath $wasmBindgenPath) {
    $currentVersion = & $wasmBindgenPath --version

    if ($LASTEXITCODE -eq 0 -and $currentVersion -match [regex]::Escape($toolVersion)) {
        $installWasmBindgen = $false
    }
}

if ($installWasmBindgen) {
    Write-Host "Installing wasm-bindgen-cli $toolVersion..."

    & cargo install wasm-bindgen-cli --version $toolVersion --locked --force

    if ($LASTEXITCODE -ne 0) {
        throw "Failed to install wasm-bindgen-cli $toolVersion."
    }
}

if (-not (Test-Path -LiteralPath $wasmBindgenPath)) {
    throw "Could not find wasm-bindgen executable: $wasmBindgenPath"
}

$installedVersion = & $wasmBindgenPath --version

if ($LASTEXITCODE -ne 0 -or $installedVersion -notmatch [regex]::Escape($toolVersion)) {
    throw "Expected wasm-bindgen version $toolVersion, but found: $installedVersion"
}

# Install the WebAssembly compilation target.
Write-Host "Installing Rust target: $wasmTarget"

& rustup target add $wasmTarget

if ($LASTEXITCODE -ne 0) {
    throw "Failed to install Rust target $wasmTarget."
}

# Build the Rust OCR WebAssembly module.
$cargoManifest = Join-Path $crateRoot 'Cargo.toml'

if (-not (Test-Path -LiteralPath $cargoManifest)) {
    throw "Rust Cargo manifest not found: $cargoManifest"
}

Write-Host 'Building Rust OCR WebAssembly module...'

& cargo build --manifest-path $cargoManifest --target $wasmTarget --release

if ($LASTEXITCODE -ne 0) {
    throw 'Rust OCR WebAssembly compilation failed.'
}

# Generate JavaScript bindings and WebAssembly output.
New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null

$wasmFile = Join-Path $crateRoot 'target/wasm32-unknown-unknown/release/professionalhub_ocr_wasm.wasm'

if (-not (Test-Path -LiteralPath $wasmFile)) {
    throw "Compiled WebAssembly file not found: $wasmFile"
}

Write-Host 'Generating wasm-bindgen JavaScript bindings...'

& $wasmBindgenPath $wasmFile --target web --out-dir $outputRoot --out-name ocr_wasm

if ($LASTEXITCODE -ne 0) {
    throw 'wasm-bindgen failed to generate JavaScript bindings.'
}

# Verify generated WebAssembly assets.
$requiredWasmFiles = @(
    (Join-Path $outputRoot 'ocr_wasm.js'),
    (Join-Path $outputRoot 'ocr_wasm_bg.wasm')
)

foreach ($file in $requiredWasmFiles) {
    if (-not (Test-Path -LiteralPath $file) -or (Get-Item -LiteralPath $file).Length -eq 0) {
        throw "Required WebAssembly output is missing or empty: $file"
    }
}

# Download and verify OCR model files.
New-Item -ItemType Directory -Force -Path $modelRoot | Out-Null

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

    # Reuse an existing model only when its checksum matches.
    if (Test-Path -LiteralPath $destination) {
        $existingHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash.ToLowerInvariant()

        if ($existingHash -eq $model.Sha256) {
            Write-Host "Verified existing OCR model: $($model.Name)"
            continue
        }

        Remove-Item -LiteralPath $destination -Force
    }

    $modelUrl = "https://ocrs-models.s3-accelerate.amazonaws.com/$($model.Name)"

    Write-Host "Downloading OCR model: $($model.Name)"

    Invoke-WebRequest -Uri $modelUrl -OutFile $temporary

    $downloadedHash = (Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash.ToLowerInvariant()

    if ($downloadedHash -ne $model.Sha256) {
        Remove-Item -LiteralPath $temporary -Force -ErrorAction SilentlyContinue
        throw "OCR model integrity check failed for $($model.Name)."
    }

    Move-Item -LiteralPath $temporary -Destination $destination -Force

    Write-Host "Downloaded and verified: $($model.Name)"
}

Write-Host ''
Write-Host 'OCR WebAssembly build completed successfully.' -ForegroundColor Green
Write-Host "Output directory: $outputRoot"
