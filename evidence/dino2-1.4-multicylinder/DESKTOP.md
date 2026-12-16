# Desktop multicilíndrico — auditoría de alcance

La shell 1.3.1 y sus pruebas históricas se mantuvieron en la pasada `scripts/verify.ps1`; el Desktop smoke recorrió navegación y ventanas existentes. Esto no valida todavía flujos 1.4.

En el código auditado inicialmente no se identificó una interfaz de plantilla V12/W12, editor de arquitectura generalizada, tabla visual de muñequillas ni diagrama de fases de ciclo 360°/720°. Tampoco se encontró editor gráfico de grafo de red 0D/1D generalizada. Estos requisitos siguen pendientes de implementación y prueba con la aplicación real.

## Flujo de aceptación requerido

1. Abrir bienvenida y crear V12 desde plantilla.
2. Cambiar geometría de bancada y orden de encendido; visualizar fases y cilindrada.
3. Crear W12 de cuatro filas, inspeccionar ángulos internos y offsets axiales.
4. Editar una bancada y luego un solo cilindro sin presentar 12 formularios simultáneos.
5. Configurar colector común y por bancada mediante asistente/plantilla; correr Verificar y seguir el error al campo.
6. Simular un punto y ver resultado total/individual.
7. Guardar, cerrar, reabrir y reproducir proyecto V12/W12 guardado.
8. Repetir en 1366×768 y 1920×1080; medir acciones, errores y ventanas.

La revisión UX de 1.3.1 documenta principios y problemas parciales en `evidence/dino2-1.3.1-ux-final-review/`. Esta ronda no cambia ese dictamen; el trabajo 1.4 debe preservar revelación progresiva, diagnóstico visible y resultado principal compacto.
