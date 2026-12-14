# Regresión integral

Fecha: 2026-12-14. SDK local: .NET 10.0.100. Ejecución desde la raíz del repositorio:

```powershell
& .\evidence\final-stage-01-numerical-closure\ejecutar-regresion-completa.ps1
```

El script compila `Dino2.slnx` con `--no-restore`, ejecuta los bancos especializados 2T y después los ejecutables de pruebas de las siete áreas. Devuelve error ante el primer comando fallido y termina con `FULL_REGRESSION=PASS` si completa la secuencia. No instala SDK ni restaura paquetes.

## Resultado de esta ejecución

- `dotnet build Dino2.slnx --no-restore`: correcto, 0 advertencias y 0 errores.
- Bancos 2T especializados: barrido Blair, contratos predictivos/importación CFD, termoquímica, mecanismos, reversión, transfer independiente simple y múltiple, permutación de orden, paquetes heterogéneos y estado multicilíndrico (bancos general, perfiles, reinicio y colectores compartidos): todos pasaron.
- `Dino2.TwoStroke.Tests`: suite completa pasada; incluye geometría/malla, reed, conservación, barrido, periodicidad, determinismo, variantes, límites, almacenamiento y CSV. Se corrigió una expectativa mojibake en la prueba de etiquetas del estado; el formato UTF-8 producido por el solver era correcto.
- `Dino2.Tests`: 43/43 grupos pasaron.
- `Dino2.Reactive.Tests`: 17/17 grupos pasaron.
- `Dino2.Multicylinder.Tests`: pasó, con escenarios de cilindro aislado/compartido para 1–4 cilindros, balances de masa, elementos y energía, periodicidad, no convergencia y cancelación.
- `Dino2.FourStroke.Tests`: 25/25 grupos pasaron.
- `Dino2.Studies.Tests`: 7/7 grupos pasaron.
- `Dino2.Desktop.Tests`: pasó. El smoke WPF incluye 51/51 checks de la ventana 4T, 11/11 checks de estudios y los bancos UI de 2T, multicilíndrico, almacenamiento, auditoría, calibración, shell y pulido.
- Resultado del proceso completo: código de salida 0 y `FULL_REGRESSION=PASS`.

La secuencia incluye almacenamiento de proyectos y CFD a través de los bancos de contrato/importación, además de termoquímica reactiva. El modelo 4T se ejecutó como regresión existente, sin modificarlo. Las salidas numéricas de etapa 1, incluidos trazas y CSV, están junto a este informe; no se conservaron capturas de consola en un archivo porque la redirección de PowerShell mezclaba codificaciones. El script ejecutable y este resumen identifican de forma reproducible cada suite.

## GPB/QUB y límite de interpretación

Los replay GPB con presión inicial de 101325 Pa y 100000 Pa completaron (95 filas cada uno). La repetición cambia el caudal calculado alrededor de 1,36 % en el punto indicado; no se usa para ajustar el solver ni se presenta como verificación de las ramas físicas independientes.

Los casos QUB-SP de entrada/salida, base y rugosidad hipotética, conservaron masa dentro de la tolerancia numérica registrada (~1e-18 kg). La comparación publicada no cierra ambas direcciones por igual: para el caso base de salida, la relación final de masa es 0,8469 frente a 0,866 publicada; para entrada, 1,1097 frente a 1,311. La variante de rugosidad mejora salida a 0,8679 y da 1,0957 en entrada. El contraste de entrada sigue siendo una limitación del caso/modelo, no un permiso para calibrar a posteriori. CSV y logs individuales: `qubsp-*.csv`, `GPB-REPLAY*.csv` y `gpb-*.log`.

Esta regresión cierra compatibilidad y ejecución del software. No convierte GPB/QUB ni los fixtures de X30 en validación experimental de la geometría real de runners; ver `LIMITACIONES.md` y `DICTAMEN.md`.
