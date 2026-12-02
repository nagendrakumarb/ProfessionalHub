$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$crateRoot = Join-Path $projectRoot 'OcrWasm'
$outputRoot = Join-Path $projectRoot 'wwwroot\ocr-wasm'
$modelRoot = Join-Path $outputRoot 'models'
$wasmTarget = 'wasm32-unknown-unknown'

$userCargoBin = Join-Path $env:USERPROFILE '.cargo\bin'
if (Test-Path -LiteralPath $userCargoBin) { $env:PATH = "$userCargoBin;$env:PATH" }
$vswhere = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
if (Test-Path -LiteralPath $vswhere) {
    $vsInstall = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    if ($vsInstall) {
        $devCommand = Join-Path $vsInstall 'Common7\Tools\VsDevCmd.bat'
        if (Test-Path -LiteralPath $devCommand) {
            $devEnvironment = & $env:ComSpec /d /c "call `"$devCommand`" -no_logo >nul && set"
            foreach ($line in $devEnvironment) {
                $separator = $line.IndexOf('=')
                if ($separator -gt 0) {
                    [Environment]::SetEnvironmentVariable($line.Substring(0, $separator), $line.Substring($separator + 1), 'Process')
                }
            }
        }
    }
}
if (-not (Get-Command cargo -ErrorAction SilentlyContinue)) {
    throw 'Rust and Cargo are required. Install the stable Rust toolchain, then rerun this script.'
}
$wasmBindgen = (Get-Command wasm-bindgen -ErrorAction SilentlyContinue).Source
if ($wasmBindgen -and (& $wasmBindgen --version) -notmatch '0\.2\.100') { $wasmBindgen = $null }
if (-not $wasmBindgen) {
    $toolVersion = '0.2.100'
    $toolTarget = 'x86_64-pc-windows-msvc'
    $toolDirectory = Join-Path $env:TEMP "professionalhub-wasm-bindgen-$toolVersion"
    $toolExecutable = Join-Path $toolDirectory 'wasm-bindgen.exe'
    if (-not (Test-Path -LiteralPath $toolExecutable)) {
        $archive = Join-Path $env:TEMP "wasm-bindgen-$toolVersion-$toolTarget.tar.gz"
        $download = "https://github.com/wasm-bindgen/wasm-bindgen/releases/download/$toolVersion/wasm-bindgen-$toolVersion-$toolTarget.tar.gz"
        Invoke-WebRequest -Uri $download -OutFile $archive
        New-Item -ItemType Directory -Force -Path $toolDirectory | Out-Null
        tar -xzf $archive -C $toolDirectory --strip-components=1
    }
    if (-not (Test-Path -LiteralPath $toolExecutable)) {
        throw "Could not find wasm-bindgen $toolVersion in $toolDirectory."
    }
    $wasmBindgen = $toolExecutable
}

rustup target add $wasmTarget
cargo build --manifest-path (Join-Path $crateRoot 'Cargo.toml') --target $wasmTarget --release
New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null
$wasmFile = Join-Path $crateRoot 'target\wasm32-unknown-unknown\release\professionalhub_ocr_wasm.wasm'
& $wasmBindgen $wasmFile --target web --out-dir $outputRoot --out-name ocr_wasm

New-Item -ItemType Directory -Force -Path $modelRoot | Out-Null
$models = @(
    @{ Name = 'text-detection.onnx'; Sha256 = 'a917b23dbd9524b465df7e922641b3ff2981623df4ded5a0234004ef2fee7cfe' },
    @{ Name = 'text-recognition.onnx'; Sha256 = '86c145c2edb96c8caed5b1ebb8f44d706408922211451c309c625157dd6061c5' }
)
foreach ($model in $models) {
    $destination = Join-Path $modelRoot $model.Name
    if (Test-Path -LiteralPath $destination) {
        $existingHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($existingHash -eq $model.Sha256) { continue }
        Remove-Item -LiteralPath $destination -Force
    }
    $temporary = "$destination.download"
    $modelUrl = "https://ocrs-models.s3-accelerate.amazonaws.com/$($model.Name)"
    Invoke-WebRequest -Uri $modelUrl -OutFile $temporary
    $downloadedHash = (Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($downloadedHash -ne $model.Sha256) {
        Remove-Item -LiteralPath $temporary -Force
        throw "OCR model integrity check failed for $($model.Name)."
    }
    Move-Item -LiteralPath $temporary -Destination $destination -Force
}
