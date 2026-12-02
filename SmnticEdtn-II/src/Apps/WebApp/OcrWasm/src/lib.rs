use std::sync::Arc;

use sceptre::{
    model_descriptors as sceptre_model_descriptors, Backend, Image, Language, ModelRole,
    OcrConfig, ReadOptions, Reader, VerifiedModelProvider,
};
use wasm_bindgen::prelude::*;

// wasm-bindgen's descriptor interpreter evaluates exported descriptor functions
// before normal browser startup. On some Rust/LLVM toolchains, linked WASM
// constructor functions have not yet run at that point, which can make
// wasm-bindgen itself panic with "Read a negative address value from the stack".
// Explicitly invoke the linker-generated constructor dispatcher from the
// wasm-bindgen start hook. This is a build-time compatibility workaround; it
// does not add a server dependency or change the OCR API.
#[cfg(target_family = "wasm")]
mod wasm_constructor_workaround {
    // `use` declarations in the parent module are not inherited by child modules.
    use wasm_bindgen::prelude::wasm_bindgen;

    unsafe extern "C" {
        fn __wasm_call_ctors();
    }

    #[wasm_bindgen(start)]
    pub fn run_wasm_constructors() {
        // SAFETY: __wasm_call_ctors is emitted by wasm-ld for WASM modules with
        // constructor entries and is the designated dispatcher for those entries.
        unsafe { __wasm_call_ctors() };
    }
}

/// Return the exact model artifacts required by this build.
/// The browser fetches these from their immutable Hugging Face revisions, verifies
/// their SHA-256 digests, and supplies the bytes to `OcrEngine`.
#[wasm_bindgen(js_name = getModelManifest)]
pub fn get_model_manifest() -> Result<String, JsValue> {
    let config = browser_config();
    let descriptors = sceptre_model_descriptors(&config).map_err(js_error)?;

    let manifest = descriptors
        .iter()
        .map(|descriptor| {
            let role = match &descriptor.role {
                ModelRole::Detector => "detector",
                ModelRole::Recognizer(_) => "recognizer",
            };
            serde_json::json!({
                "name": &descriptor.name,
                "repo": &descriptor.repo,
                "revision": &descriptor.revision,
                "file": &descriptor.file,
                "sha256": &descriptor.sha256,
                "role": role
            })
        })
        .collect::<Vec<_>>();

    serde_json::to_string(&manifest).map_err(js_error)
}

/// English OCR engine for the browser. Model bytes are host-supplied so they can
/// be downloaded, integrity-checked, and cached by the JavaScript worker without
/// relying on a filesystem or a server-side OCR service.
#[wasm_bindgen]
pub struct OcrEngine {
    reader: Reader,
}

#[wasm_bindgen]
impl OcrEngine {
    #[wasm_bindgen(constructor)]
    pub fn new(detection_model: &[u8], recognition_model: &[u8]) -> Result<OcrEngine, JsValue> {
        if detection_model.is_empty() || recognition_model.is_empty() {
            return Err(JsValue::from_str("The OCR model files are empty."));
        }

        let config = browser_config();
        let mut descriptors = sceptre_model_descriptors(&config).map_err(js_error)?;
        if descriptors.len() != 2 {
            return Err(JsValue::from_str(
                "The English OCR model manifest must contain one detector and one recognizer.",
            ));
        }

        let detector_descriptor = descriptors.remove(0);
        let recognizer_descriptor = descriptors.remove(0);
        if !matches!(&detector_descriptor.role, ModelRole::Detector)
            || !matches!(
                &recognizer_descriptor.role,
                ModelRole::Recognizer(Language::English)
            )
        {
            return Err(JsValue::from_str(
                "The OCR model manifest is not in the expected English configuration.",
            ));
        }

        let provider = VerifiedModelProvider::new([
            (
                detector_descriptor,
                Arc::<[u8]>::from(detection_model.to_vec()),
            ),
            (
                recognizer_descriptor,
                Arc::<[u8]>::from(recognition_model.to_vec()),
            ),
        ])
        .map_err(js_error)?;

        // build_warmed initializes the CRAFT and CRNN inference plans once. Sceptre's
        // wasm32 path uses sequential crop/CTC execution and does not require
        // SharedArrayBuffer, COOP/COEP headers, or a threaded WASM runtime.
        let reader = Reader::builder()
            .config(config)
            .model_provider(Arc::new(provider))
            .build_warmed()
            .map_err(js_error)?;

        Ok(Self { reader })
    }

    /// Analyze row-major RGBA pixels copied from a browser Canvas.
    /// Returns the complete Sceptre result as JSON, including recognized lines,
    /// quadrilateral coordinates, and per-line confidence values.
    #[wasm_bindgen(js_name = getText)]
    pub fn get_text(&self, width: u32, height: u32, pixels: &[u8]) -> Result<String, JsValue> {
        let expected = (width as usize)
            .checked_mul(height as usize)
            .and_then(|pixel_count| pixel_count.checked_mul(4))
            .filter(|length| *length <= 200_000_000)
            .ok_or_else(|| JsValue::from_str("The image is too large for local OCR."))?;

        if width == 0 || height == 0 || pixels.len() != expected {
            return Err(JsValue::from_str(&format!(
                "OCR received invalid image dimensions or pixel data ({}x{}, {} bytes received, {} expected).",
                width,
                height,
                pixels.len(),
                expected
            )));
        }

        // Sceptre accepts RGB8. Composite transparent pixels onto white so that
        // transparent PNG text is not accidentally interpreted against black.
        let mut rgb = Vec::with_capacity((width as usize) * (height as usize) * 3);
        for rgba in pixels.chunks_exact(4) {
            let alpha = u16::from(rgba[3]);
            let inverse_alpha = 255 - alpha;
            for channel in &rgba[..3] {
                let value = (u16::from(*channel) * alpha + 255 * inverse_alpha + 127) / 255;
                rgb.push(value as u8);
            }
        }

        let image = Image::from_rgb8(width, height, rgb).map_err(js_error)?;
        let result = self
            .reader
            .recognize(&image, &ReadOptions::default())
            .map_err(js_error)?;

        serde_json::to_string(&result).map_err(js_error)
    }
}

fn browser_config() -> OcrConfig {
    let mut config = OcrConfig::default();
    config.model.languages = vec![Language::English];
    config.model.backend = Backend::Tract;

    // Sceptre's Tract backend runs CRAFT on a fixed square detection canvas.
    // The default 2560px canvas is unnecessarily expensive for browser WASM,
    // especially for narrow receipt photos. 1280px preserves the native longest
    // dimension of the current 720x1280 receipt while reducing detector work
    // substantially. This is a deliberate speed/accuracy trade-off; validate
    // small thermal-print recognition against the receipt test corpus.
    config.detection.canvas_size = 1280;

    config
}

fn js_error(error: impl std::fmt::Display) -> JsValue {
    JsValue::from_str(&error.to_string())
}
