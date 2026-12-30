# Errores frecuentes

| Mensaje/situación | Comprobación / acción |
|---|---|
| Campo numérico inválido | Ingrese un número finito; los campos Design Tools usan punto decimal. El error no se sustituye por el default. |
| Cámara de expansión con largo no positivo | Cambie la geometría/objetivo/supuesto acústico y revise la longitud calculada; no se recorta automáticamente. |
| Perfil o condición fuera de dominio | Revise entradas, rango, modelo y plano; no fuerce la convergencia ni extrapole. |
| Checkpoint incompatible | Compare versión, runtime, seed, presupuesto, configuración, observaciones, bindings y huella. Inicie una campaña nueva solo si acepta perder continuidad. |
| DXF se ve pequeño/grande | Compruebe `$INSUNITS=4`, importar en mm y no aplicar doble escala. El DXF es 2D. |
| Exportación/reemplazo denegado | Revise carpeta destino, permisos/bloqueo y no escriba encima de una entrada. Guarde en otra ruta. |
| Error de calibración | Preserve stderr, JSON de campaña y log; confirme CSV, columnas, unidades, sigma y covarianzas. |

Conserve el mensaje, ruta de archivo de prueba y log. No copie proyectos privados al reporte de diagnóstico sin autorización.
