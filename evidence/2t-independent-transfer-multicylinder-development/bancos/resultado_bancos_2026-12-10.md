# Resultados de bancos conservativos 2T

SDK usado: .NET 10.0.100 ya instalado en `%USERPROFILE%\.dotnet`.

| Banco | Resultado | Métrica observada |
|---|---|---|
| Blair termodinámico: compresión/expansión | PASS | residuo de masa y especies 0; residuo de energía ≤ `9.24e-14 J` |
| Transfers simultáneos/intercambio/bypass/retorno | PASS | residuo de masa ≤ `5.43e-20 kg`; trazador ≤ `6.58e-21 kg`; energía ≤ `3.63e-14 J` |
| Nacimiento zonal | PASS | residuo de masa/trazador `5.18e-21 kg`; energía `8.49e-16 J` |
| Agotamiento zonal refinado | PASS | masa relativa `9.04e-17`; especies relativas ≤ `1.69e-15`; energía `1.23e-6 J` (`2.02e-8` relativo) |
| Un transfer independiente + Blair SCRE | PASS | cierre energético `1e-7 J`; cierre de trazador `1e-13 kg`; paquete TransferJet y SR zonal presentes |
| Dos transfers independientes simétricos y permutación | PASS | cierres energético/trazador; la traza de presión es idéntica al permutar runners; cada cara retiene especie, masa, trazador y entalpía |
| Dos/tres/cuatro cilindros genéricos | PASS | periodicidad global; balance energético del sistema y de cada cilindro; trazador por cilindro ≤ `1e-9 kg`; SR zonal local presente |
| Multicilindro frente a monocilindro aislado | PASS | potencia de eje por cilindro difiere ≤ `0.72 W`; masa fresca atrapada difiere ≤ `1.11e-8 kg` |
| Perfil personalizado indexado por cilindro | PASS | dos perfiles incrementales distintos, ambos conservados y periódicos |
| Contratos predictivos 2T | PASS | `2T_PREDICTIVE_CONTRACTS=PASS` |

Los bancos zonales reportan residuos de paso conservativo a precisión de redondeo. Las diferencias de la prueba de equivalencia monocilíndrica son el error periódico residual de la tolerancia de convergencia del ciclo, sin recalibración de parámetros.

## Alcance pendiente

Estos bancos no sustituyen la validación de flujos independientes con paquetes 1D simultáneos de temperatura y composición deliberadamente diferentes, ni la campaña X30 Senior/Junior. Tampoco habilitan `BlairJetReach` para varios jets. Se mantuvo esa guarda física hasta disponer de una ley de acceso multi-jet caracterizada.
