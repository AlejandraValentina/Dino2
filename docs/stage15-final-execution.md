# Stage 15 final execution record

Execution started from `stage15b/science` at `f5e6a6cefb01a38d1794cf16d985599ee1c68b9b`.

## Changes

- The coupled 2T integrator now computes each reed event fraction against the same accepted-step candidate, then advances to the earliest event. This removes the member-order-dependent `0.4` shortening produced by sequentially applying `0.5` and `0.8` fractions.
- The coupled-network 2,000,000-attempt limit now reports `WorkBudgetExceeded` instead of `NumericalFailure`. The last fully accepted state remains the integration endpoint. This limit remains a fixed implementation limit; it is not yet a user-configurable budget.

## Verification run

Machine: Windows x64, .NET SDK 10.0.404 from `E:\dino2\.tools\dotnet`, runtime 10.0.15. Command: `./scripts/verify.ps1`, with that SDK directory prepended to `PATH` because the repo's local `.tools/dotnet` directory is absent. The script completed successfully on the changed source tree. It built Release with 0 warnings and 0 errors; Core, 4T, reactive, 2T, multicylinder, studies, and Desktop checks passed; CLI 2T and 4T reference runs completed. The run used the same source tree recorded in commit `4b473614cf708a609719a4bae61a1689f8b2cf2e`; only this execution record was added afterward.

Portable command: `./scripts/publish.ps1`. The ZIP was extracted to `artifacts/portable-smoke-final` and tested with `./scripts/smoke-publish.ps1 -Application artifacts/portable-smoke-final/Dino2.Desktop.exe`. The extracted executable opened, calculated the default 4T case, opened the independent Otto reference, loaded `coreclr.dll` from its own extracted directory, and completed the 11/11 RPM MUSCL 1D run. The smoke script does not exercise 2T or multired save/reopen/export.

Portable SHA-256 at generation: `A483BC958820E82845973E783EAB5E8DB21D2A7EFE799984E0910D04A32EE45F` (`artifacts/Dino2-win-x64.zip`). Recompute after any code or packaging change.

## Remaining closure work

This execution record does not claim the requested Stage 15 scientific verdict. The final mission's full acceptance matrix has not been executed here: configurable work budgets and restart compatibility, certified Cd trace propagation and exposure accumulation, acoustic load coupled into the production network, and the complete factorial/resolution/profile campaigns still need closure evidence. The archived independent banks remain preserved at `E:\dino2-research\stage15-final`. Experimental Cd/trace, impedance, structural, thermal and engine validation remain Stage 16 calibration items as declared by that dossier.
