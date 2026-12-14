# Third-party notices

## Block placer and Eyes

Interactive blueprint pages include [YunoTheAlien’s Blueprint engine](https://github.com/YunoTheAlien/capri-abliterated-desktop/blob/d93a5c06dc693db2984c1fd6964359e6cff58442/_Modules/_Shared/src/blueprints/core.js), copyright (c) 2026 YunoTheAlien. The original module is in `assets/blueprints/core.js` with its [MIT licence](assets/blueprints/LICENSE). Each exported page includes the notice and licence.

Capri’s Windows Block placer adapts the whole-block version 1 blueprint format, rotation, sightline and Eyes algorithms from [DesktopNeon by YunoTheAlien](https://github.com/YunoTheAlien/capri-abliterated-desktop/tree/d93a5c06dc693db2984c1fd6964359e6cff58442). The relevant upstream sources are `_Modules/BlockPlacer/src/block-placer-web/js/main.js`, `mesher.js`, `app/SkillsEyes.cs` and `app/SkillsCard.cs`. Capri source adaptations retain the [PolyForm Noncommercial 1.0.0 licence and notices](LICENSE.md).

Image inspection uses [NanoDet-Plus](https://github.com/RangiLyu/nanodet) by RangiLyu, under Apache 2.0, with the Windows ML-compatible ONNX export from DesktopNeon. The original licence and export notice are in `lib/nanodet/` and in the Windows image inspector’s Model notices.

On Mac and Linux the Block placer shares the same blueprint, sightline and Eyes code, and image inspection runs the same NanoDet-Plus export with [ONNX Runtime](https://github.com/microsoft/onnxruntime), copyright (c) Microsoft Corporation, under the MIT licence. The Linux package carries its licence under `licenses/`, and the image inspector’s Model notices show NanoDet-Plus’s. Text in pictures is read by [Tesseract](https://github.com/tesseract-ocr/tesseract) when it is installed; Capri doesn’t ship it.

## Husk mode

Took inspiration from Mochiiwuff's work when it was under an MIT Licence (capri-desktop 0.4.3, commit f839580), exclusively for husk mode.

## Speech models

Her own ears run [NVIDIA Parakeet TDT 0.6B v2](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v2) for English and Parakeet TDT 0.6B Ultra for her other 24 languages: Ultra's weights are by Moondream, trained from [nvidia/parakeet-tdt-0.6b-v3](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3). Both are licensed [CC-BY-4.0](https://creativecommons.org/licenses/by/4.0/), and the int8 ONNX exports are by sherpa-onnx (Apache-2.0). Neither NVIDIA nor Moondream endorses Capri.

When you ask for one, her free voice fetches a [Piper](https://huggingface.co/rhasspy/piper-voices) voice for a language Kokoro can't speak, from [sherpa-onnx's packed copies](https://github.com/k2-fsa/sherpa-onnx/releases/tag/tts-models) (Apache-2.0). Capri doesn't ship them. The Piper voice models are MIT; each voice's recordings keep their own licence:

- CC0: Jirka (Czech), Nathalie (Dutch), Harri (Finnish), Thorsten (German), Anna (Hungarian), Aivars by Raivis Dejus (Latvian), Gosia (Polish), Mihai (Romanian), Lili (Slovak), Denis (Russian), Talesyntese (Norwegian), Chaowen (Chinese), Chitwan (Nepali), Ganji (Persian).
- [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/): Artur by Peter Pisljar from the ARTUR studio recordings (Slovenian), Alma by yeagersthlm from Språkbanken's NST recordings (Swedish), Maider from itzune's recordings (Basque), VAIS-1000 (Vietnamese).
- [CC BY-SA 3.0 ES](https://creativecommons.org/licenses/by-sa/3.0/es/): Ona from UPC's Festcat recordings (Catalan).
- MIT: Fasih by Ihor Shevchuk (Urdu).
- [Apache 2.0](https://www.apache.org/licenses/LICENSE-2.0): Lada from Yehor Smoliakov's ukrainian-tts-datasets (Ukrainian).

Several are fine-tuned from Piper's hifi_tts_92 voice, from NVIDIA's [Hi-Fi TTS](https://www.openslr.org/109/) recordings of Cori Samuel (CC BY 4.0). None of their makers endorses Capri.

## QR codes

Capri Remote's pairing QR code (app/RemoteQr.cs) is ported from Project Nayuki's [QR Code generator library](https://www.nayuki.io/page/qr-code-generator-library), Copyright (c) Project Nayuki, under the [MIT License](https://opensource.org/licenses/MIT). The licence text is in the file's header.

## Arch v0.8.6.1 native adaptations

The click animation is by **mixmix312352**, reused from the pinned upstream click strip. The stand/orientation, editor PanelArt and CapriMainframe-Bold font are reused from lachydotmcg/capri-desktop v0.8.6.1 under the existing project terms. Preserve upstream LICENSE.md and notices. Original Mochiiwuff source attribution remains https://github.com/mochiiwuff/capri-desktop. No generated visual media was added.

The Linux native font bootstrap adapts SkiaSharp’s MIT-licensed LibraryLoader isolation flag from PR2247, merge `482e6ee2913a08a7cad76520ccf5fbce97c7c23b`. Its source provenance and MIT license are retained in `docs/provenance/SkiaSharp`; packaged HarfBuzzSharp and SkiaSharp dependency pins are unchanged.

## Room 3D

Capri Remote's Room draws her with [three.js](https://threejs.org) r170 (three.module.min.js in `site/remote/vendor/three/`), Copyright (c) 2010-2024 three.js authors, under the [MIT License](https://opensource.org/licenses/MIT). The licence text is in `site/remote/vendor/three/LICENSE`.

## Room cutout

Capri Remote's Room on a PC webcam finds you in the picture with [MediaPipe Tasks Vision](https://github.com/google-ai-edge/mediapipe) 0.10.21 (`vision_bundle.js` and its SIMD wasm in `site/remote/vendor/mediapipe/`) and the MediaPipe selfie segmenter model (`selfie_segmenter.tflite`), Copyright Google LLC, under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0). The licence text is in `site/remote/vendor/mediapipe/LICENSE`.

## Capri Camera

Capri Camera, the virtual camera that shows her Room in other apps, is built from [softcam](https://github.com/tshino/softcam) (commit d1acde4, renamed to Capri Camera with its own class ID), Copyright (c) 2020 tshino, under the MIT License, and the DirectShow Base Classes from [Windows classic samples](https://github.com/microsoft/Windows-classic-samples), Copyright (c) Microsoft Corporation, under the MIT License. The source and licence text are in `native/softcam/`.
