# Portable 2.6

Stage16 Release completo pasó antes del primer empaquetado (`scripts/verify-stage16.ps1`, exit 0). Primer ZIP de commit 61ff8a2: integridad, manifiesto, runtime, calibraciones CLI, continuidad, Cd y acústica pasaron; su auditoría WPF venció al buscar el ciclo Otto tras navegar entre documentos. Otto/4T pasaron en un smoke aislado. Se corrigió el harness: los IDs WPF duplicados se aíslan delegando Otto a un proceso fresh; los scripts con etiquetas acentuadas se guardan UTF-8 con BOM para Windows PowerShell 5. Reruns manuales de auditoría Desktop, smoke Otto y calibración Desktop sobre la extracción pasaron.

Pendiente: publicar un segundo ZIP desde el commit que contiene esos fixes y ejecutar `scripts/verify-stage16-portable.ps1` íntegro. No declarar portable PASS hasta que el verificador emita `STAGE16_PORTABLE=PASS`.
