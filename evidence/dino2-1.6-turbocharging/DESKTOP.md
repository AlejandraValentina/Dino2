# Desktop 1.6: turbocharging

The generalized 4T supercharging dialog now offers atmospheric, prescribed-pressure, crankshaft-driven Roots/screw/centrifugal, and single-turbo Roots/screw/centrifugal modes. The turbo mode exposes shaft inertia, bearing torque, initial and maximum speed, turbine area and efficiencies, optional pressure-proportional wastegate, intercooler, bypass, and compressor/turbine map inputs. Compressor maps accept CSV; turbine maps accept CSV or JSON. Imported map metadata and domain checks are retained by the Core component and project format.

Turbo results show the turbine work, turbo-compressor work, each shaft speed, and mean shaft residual. The configuration and operating result survive generalized 4T project save/open. The physical network editor retains turbine and wastegate links. Existing 2T mechanical-supercharger controls remain available.

## Verification performed

`Dino2.Desktop.Tests --supercharging-desktop` ran the real WPF application and passed the existing V8 atmospheric, Roots/intercooler, centrifugal-map, and 2T Roots/intercooler flows. The added V4 case applied a Roots turbo with wastegate, converged, displayed shaft balance, saved and reopened its result. The smoke also captured the existing 1366×768 and 1920×1080 layouts. Core tests cover map parsing and evaluation; the Desktop smoke uses the generic turbine model rather than a manufacturer map.

## Current limits

- The basic dialog configures one turbo on one common intake and exhaust group. It does not yet provide a multi-turbo or per-bank setup wizard, or a twin-scroll topology editor.
- A turbine map can be imported, but the Desktop has no turbine-map operating-point plot yet.
- The Desktop has no complete interactive turbo schematic, dedicated advanced turbo diagnostics panel, or time-series charts for shaft state.
- The 2T Desktop path remains the 1.5 mean-coupled mechanically driven compressor; no turbo is coupled to the 2T host.
- Replacing an existing physical turbo configuration through the basic dialog is not supported: `ApplySingleTurbo` is deliberately defined for a graph without prior active supercharging components. Edit its links in the physical network editor or start from an unconfigured network.

The generic turbine area/efficiency path is an identified engineering approximation. Imported stationary maps are quasi-steady under the host's periodic cycle solution and do not resolve turbine internal pulsating aerodynamics or a fully transient engine/turbo response.
