# Obsoleto

Código que no usan los 5 sets finales (ni sus prefabs, ni otro código en uso). Se movió aquí el 29/11/2026 en lugar de borrarlo; lo siguen usando algunas escenas de prueba.

| Script | Por qué |
|---|---|
| `Collectibles/CollectiblePickup`, `CollectibleVisual` | Versión antigua del pickup; la actual es `Collectibles/Collectible` |
| `Core/NoiseMath`, `Player/PlayerNoise` | Sistema de ruido antiguo (radio fijo por eventos); ahora los pasos son de Senses (`FootstepNoiseLevels`) |
| `Player/NoiseRangeDisplay`, `Enemies/HearingRangeDisplay` | Círculos de oído; los sustituyen las ondas de `FootstepNoiseWaves` |
| `Enemies/TrainingDummy`, `UI/HUDTestInput` | Objetivo de prueba y teclas de prueba del HUD |
| `TestRoom/TestRoomManager`, `TestRoomStation`, `TestRoomResumeOnKey` | Solo para la escena SensesTestRoom (`TestRoomCamera` sí se usa y está en `Core`) |

Se mantienen fuera de Obsoleto aunque no estén puestos como componente: `Collectible`, `Weapon` y `Projectile` (clases base), `IDamageable`, `NoiseEvents`, `NoiseRingFlash`, `CameraShake`, `DebugRanges`, `DebugShapes` (los usa otro código) y `HeartPickup` (corazones: función del GDD aún sin colocar).
