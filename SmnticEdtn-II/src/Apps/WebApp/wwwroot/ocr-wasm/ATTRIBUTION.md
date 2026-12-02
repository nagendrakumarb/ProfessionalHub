# OCR model attribution

Professional Hub downloads the following unmodified models on first OCR use:

- `text-detection.onnx` — Robert Knight, `ocrs-models`, SHA-256
  `a917b23dbd9524b465df7e922641b3ff2981623df4ded5a0234004ef2fee7cfe`.
- `text-recognition.onnx` — Robert Knight, `ocrs-models`, SHA-256
  `86c145c2edb96c8caed5b1ebb8f44d706408922211451c309c625157dd6061c5`.

Source: [robertknight/ocrs model files](https://huggingface.co/robertknight/ocrs/tree/df0edd170279ab971b53e094c627255a87e1a503).
The models are distributed under [Creative Commons Attribution-ShareAlike 4.0
International](https://creativecommons.org/licenses/by-sa/4.0/). They were
trained using open datasets including HierText.

The Rust OCR engine is the [`ocrs` crate](https://github.com/robertknight/ocrs),
licensed under MIT OR Apache-2.0. Its runtime inference dependency is RTen.
