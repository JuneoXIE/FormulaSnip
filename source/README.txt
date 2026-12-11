FormulaSnip source

Build: powershell.exe -NoProfile -ExecutionPolicy Bypass -File build.ps1
Requires .NET10 SDK. The executable is self-contained; end users need no SDK/runtime installation.
The build script downloads three fixed-revision MFR assets and verifies SHA256, publishes
CPU-only win-x64 single-file runtime and appends a compressed model/license payload.
Model bytes are outside the managed assembly so the tray does not load the model into memory.
The worker validates the footer boundary and all model hashes before inference.

Program.cs: tray, single instance, worker lifecycle, cancellation/timeout and clipboard.
Windows.cs: screenshot overlay, rectangle normalization, result window and shortcut settings.
Ocr.cs: DeiT preprocessing, ONNX encoder/greedy decoder, byte-level BPE detokenization.
Settings.cs: shortcut persistence/registration transactions. Assets.cs: model footer/extraction,
strict per-job temporary directory boundaries. Runtime libraries are the unmodified Microsoft files.

Runtime model inference uses two intra-op CPU threads and one inter-op thread. At most one
worker is active from the tray. It exits after recognition; temporary model/image/result files
are removed by the GUI. The .NET host maintains its normal native-library extraction cache.

Tests covered synthetic standard formulas, preprocessing, tokenizer/EOS, blank rejection,
shortcuts, ROI boundaries, isolated single-EXE/offline execution and runtime dependencies.
DPI layout tests were relative scaling at 1x/1.5x/2x on the available test desktop. Actual
mixed-DPI multi-monitor screen selection is not asserted as tested.
