# Reproducción de la campaña

La rama científica de partida es **fbc4476**. El cambio de operador está en **a8868a6** y la revisión de procedencia para conductos segmentados está en **ec8f1a1**. La rama de UX siguió en **cb443bc**.

## Entradas y procedencia

- **LJ465Q** para el punto reproducido use **original/LJ465Q-PROXY.json**. Para la admisión segmentada use **configurations/LJ465Q-segmentos.json** y para la curva use **configurations/LJ465Q-sweep.json**.
- **X30 Senior y Junior** se reproducen desde **original/** con un operador que soporte los campos históricos. Los casos **PROXY-uv** usan el modelo puente a igual régimen. **trazado-fig9[-sweep].json** contiene la geometría reconstruida. El racor se mueve de forma independiente en **X30-Junior-montaje-brida.json**.
- **RSA125** comienza en **original/RSA125-repeticion.json**, copia de **RSA125-proxy-laminas-NO-VALIDADO.json**. **RSA125-disco.json** cambia sólo el sistema de admisión frente al caso puente, y **RSA125-ramales*.json** ensaya los ramales y la mezcla.
- **original-inputs.sha256** contiene las huellas de la evaluación recibida y **initial-trace-check.csv** contiene los rangos leídos de todas sus columnas numéricas. **parameters.csv** identifica la procedencia de las entradas de cada variante.
- **x30-measured.csv** fue extraída de la figura 10 del PDF editorial. El SHA-256 del PDF se guarda en cada fila de la serie. El par es la conversión de la potencia de la misma figura. **Dino2** informa potencia al cigüeñal con fricción modelada.

## Ejecución

Desde la raíz del repositorio, en PowerShell 7, ejecute los comandos siguientes con el ejecutable descomprimido y, si está disponible, el portable de la referencia **fbc4476**. Sustituya ambas rutas por las de su instalación.

~~~powershell
pwsh -File evidence/real-engines/reproduce.ps1 -Cli E:/Dino2/Cli/Dino2.Cli.exe -ReferenceCli E:/Dino2-base/Cli/Dino2.Cli.exe
dotnet run -c Release --project tools/ScientificAudit/Audit.csproj -- real-duct artifacts/real-engine-reproduction
python evidence/real-engines/analyze.py artifacts/real-engine-reproduction
python evidence/real-engines/plot.py
pwsh -File scripts/verify.ps1
~~~

Para regenerar el CSV de banco, descargue el PDF del [artículo de Ortenzi y Bossaglia](https://doi.org/10.3390/en16134947) y use **python evidence/real-engines/digitize-x30.py PDF evidence/real-engines/x30-measured.csv**. Los scripts de gráficos requieren **matplotlib** y el de digitalización requiere **PyMuPDF**. Las corridas que salen del dominio se registran con código 1 y conservan sus observaciones anteriores. El archivo de traza del CLI corresponde al primer régimen resuelto. Los resultados de barrido que fallan se conservan en las matrices.

## Distribución verificada

**Dino2-real-engines-win-x64-release.zip**, compilado desde el árbol limpio de **ec8f1a1**, se encuentra en el directorio **artifacts** del área de trabajo de la campaña. Archivo autosuficiente Windows x64 con Desktop y CLI. Se verificaron los 706 archivos del manifiesto tras extraer el ZIP y se ejecutaron desde el CLI extraído LJ465Q segmentado y X30 Junior con plano a 32,3 mm. Ambos devolvieron código 0. La prueba Desktop desde el ZIP verificó el runtime incluido, referencias 4T y Otto, y el guardado, la reapertura y la exportación de proyecto. La regresión integral de ec8f1a1 pasó en un árbol limpio. Véanse los [registros de verificación](verification/).

~~~text
1e0d8ba78992f3988c4248e0a68a0bbc23066f7e78614a6fd75940f266d66cfc  Dino2-real-engines-win-x64-release.zip
~~~

El operador experimental se reejecutó con el binario original. La diferencia de potencia fue 0 W para los cuatro casos. Su archivo **source.zip** tiene SHA-256 **9e946f1125faef77e4e17ceb957bbdb1f393059451ee392b129f5f11cdd97ab8** y su **Dino2.Cli.dll** tiene SHA-256 **121b27bff4f1e770a9a60a81458d5045daebb74a43fd4a9040f55f60d2810a1e**. No confundir esta reproducción con la concordancia contra el banco de motores.

[Informe científico](informe.html) · [Matriz](matrix.csv) · [Balanzas por ciclo](ledger.csv)
