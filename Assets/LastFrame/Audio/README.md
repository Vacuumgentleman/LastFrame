# Audio de Last Frame

Todos los sonidos actuales son **provisionales**: se generaron por síntesis (código) el 02/12/2026, así que no dependen de descargas ni de licencias. Funcionan en el juego desde ya y se pueden reemplazar uno por uno cuando haya algo mejor, a criterio del equipo.

## Cómo funciona

- **`GameAudio`** (`Scripts/Audio/GameAudio.cs`) es el gestor de sonido.
  - Se crea solo al arrancar el juego, sin prefab, y sobrevive a los cambios de escena.
  - Escucha los eventos que ya lanzan los scripts del juego (recoger, golpes, estados de los guardias, cámaras, puerta, reloj, jefe…) y reproduce el clip que toca.
- **Sonidos en el mundo** (guardias, pilas, suelos, cámaras):
  - Se oyen más bajo cuanto más lejos están de Ollie: volumen completo a menos de 6 m, silencio a partir de 22 m.
  - Se panean a izquierda o derecha según su lado de la pantalla.
- **`SoundLibrary`** (`Audio/Resources/SoundLibrary.asset`) es la tabla de todos los sonidos.
  - **Para reemplazar un sonido:** abrir el asset, buscar la entrada por su id y arrastrar el clip nuevo. No hay que tocar código.
  - Si una entrada tiene varios clips, se elige uno al azar cada vez.
  - Cada entrada tiene volumen, variación de tono y cuánto le afecta la distancia ("spatial").
- **Música:**
  - Menú: en el menú, el prólogo, los resultados, el final y los créditos.
  - Sigilo: en los sets. La capa de **persecución** entra encima, a tempo, mientras un guardia persigue a Ollie.
  - Jefe: en el set de El Reemplazo.
  - En la pantalla de game over no hay música: suena el remate del game over.
- **Ambiente:** el del estudio suena en todos los sets.
- **Volúmenes guardados:** `GameAudio.MusicVolume` y `GameAudio.SfxVolume` (en PlayerPrefs) quedan listos para el menú de opciones.
- **Depuración:** `GameAudio.Instance.Recent` lista los últimos 150 sonidos reproducidos.

## Lista de sonidos

| Id | Archivo(s) | Cuándo suena | Estado |
|---|---|---|---|
| `ollie.step.floor` | SFX/Ollie/SFX_Ollie_Paso_Suelo_01-04 | Pasos de Ollie en suelo normal (correr más fuerte, agachada más suave) | Provisional |
| `ollie.step.wood` | SFX/Ollie/SFX_Ollie_Paso_Madera_01-04 | Pasos en madera (tag Wood); agachada también cruje | Provisional |
| `ollie.step.carpet` | SFX/Ollie/SFX_Ollie_Paso_Alfombra_01-04 | Pasos en alfombra (tag Carpet) | Provisional |
| `ollie.crouch` / `ollie.standup` | SFX_Ollie_Agacharse / _Levantarse | Agacharse y levantarse | Provisional |
| `ollie.hurt` | SFX_Ollie_Golpe | Pierde un corazón | Provisional, **prioridad alta** |
| `ollie.bleed` | SFX_Ollie_Sangrado | Empieza el sangrado de tinta | Provisional |
| `ollie.erased` | SFX_Ollie_Borrada | Muere (la borran) | Provisional, **prioridad alta** |
| `weapon.pen.shot` | SFX/Armas/SFX_Pluma_Disparo | Disparo de la pluma | Provisional |
| `weapon.pen.empty` | SFX_Pluma_Vacia | Intento de disparar sin tinta | Provisional |
| `weapon.ink.splat` | SFX_Tinta_Impacto | La gota cae y salpica (distrae a los guardias) | Provisional |
| `weapon.corrector.swing` | SFX_Corrector_Golpe | Golpe del corrector | Provisional |
| `weapon.switch` | SFX_Arma_Cambio | Cambio de arma | Provisional |
| `pickup.ink` | SFX/Recoger/SFX_Recoger_Tintero | Recoger tintero | Provisional |
| `pickup.heart` | SFX_Recoger_Corazon | Recoger corazón | Provisional |
| `pickup.tape` | SFX_Recoger_Cinta | Recoger la cinta de memoria | Provisional, **prioridad alta** |
| `enemy.step` | SFX/Enemigos/SFX_Enemigo_Paso_01-03 | Pasos de los guardias a menos de 12 m de Ollie | Provisional |
| `enemy.suspicious` | SFX_Enemigo_Sospecha | Un guardia sospecha ("?") | Provisional, **prioridad alta** |
| `enemy.alert` | SFX_Enemigo_Alerta | Un guardia la ve y la persigue ("!") | Provisional, **prioridad alta** |
| `enemy.lost` | SFX_Enemigo_Pierde | El guardia le pierde la pista | Provisional |
| `enemy.attack` | SFX_Enemigo_Borrador | Golpe del borrador | Provisional |
| `enemy.erased` | SFX_Enemigo_Borrado | Un guardia es borrado | Provisional |
| `camera.alarm` | SFX/Camaras/SFX_Camara_Alarma | Una cámara avisa a los guardias | Provisional |
| `camera.blinded` / `camera.recovered` | SFX_Camara_Cegada / _Reinicio | Cámara cegada con tinta y su vuelta | Provisional |
| `floor.glass` | SFX/Props/SFX_Suelo_Cristales_01-03 | Pisar cristales | Provisional |
| `floor.film` | SFX_Suelo_Pelicula_01-03 | Pisar tiras de película | Provisional |
| `floor.bubble` | SFX_Suelo_Burbujas_01-03 | Pisar plástico de burbujas | Provisional |
| `prop.cans` | SFX_Prop_Latas_01-03 | Pila de latas que se cae | Provisional |
| `prop.bottles` | SFX_Prop_Botellas_01-03 | Pila de botellas que se cae | Provisional |
| `prop.reels` | SFX_Prop_Rollos_01-03 | Pila de rollos de película que se cae | Provisional |
| `prop.box` / `prop.bin` | SFX_Prop_Carton_01-02 / SFX_Prop_Cubo_01-02 | Caja o cubo que choca | Provisional |
| `door.locked` | SFX/Set/SFX_Puerta_Cerrada | Intentar salir sin la cinta | Provisional |
| `door.unlock` | SFX_Puerta_Abre | La salida se abre al recoger la cinta | Provisional |
| `door.exit` | SFX_Puerta_Salida | Ollie sale del set | Provisional |
| `projector.play` | SFX_Proyector | El proyector pasa un recuerdo (set del jefe) | Provisional |
| `timer.tick` | SFX/Reloj/SFX_Reloj_Tic | Últimos 10 segundos (más agudo en los 3 últimos) | Provisional |
| `timer.warning` | SFX_Reloj_Aviso | Entra el último minuto | Provisional |
| `timer.up` | SFX_Reloj_Fin | Se acaba el tiempo | Provisional |
| `boss.phase` / `boss.stunned` / `boss.hit` | SFX/Jefe/… | Cambio de fase, aturdido y golpe recibido de El Reemplazo | Provisional |
| `boss.defeated` / `boss.reinforcements` | SFX/Jefe/… | Derrota del jefe y llamada de refuerzos | Provisional |
| `ui.click` | SFX/UI/SFX_UI_Click | Clic en cualquier botón | Provisional |
| `ui.gameover` | SFX_UI_GameOver | Remate del game over | Provisional |
| Música menú | Music/MUS_Menu | Menús e historia (vals de caja de música) | Provisional, **prioridad alta** |
| Música sigilo | Music/MUS_Sigilo | Sets (contrabajo y vibráfono) | Provisional, **prioridad alta** |
| Música persecución | Music/MUS_Persecucion | Capa encima del sigilo al ser perseguida (mismo tempo y duración) | Provisional |
| Música jefe | Music/MUS_Jefe | Set de El Reemplazo | Provisional |
| Ambiente estudio | Ambience/AMB_Estudio | Fondo de todos los sets | Provisional |

**Prioridad alta** = lo que más se oye o lo que más comunica (música, alertas de los guardias, daño y muerte, la cinta). Conviene reemplazar eso primero.

## Pendiente o mejorable a futuro

- **Mixer:** `Audio/Mixers` sigue vacío. Hoy los volúmenes se manejan en código; un AudioMixer permitiría ducking y efectos.
- **Menú de opciones:** conectar sliders de música y efectos a `GameAudio.MusicVolume` y `SfxVolume`.
- **Voces:** no hay voces de los guardias ni de Ollie (gruñidos, "¿quién anda ahí?").
- **Sonido por tipo de guardia:** Nutria, Capibara y Sabueso suenan igual. El Sabueso podría olfatear o ladrar.
- **Música por set:** si cada set tiene su ambiente, se puede dar una pista a cada uno.
- **Variantes:** a los sonidos de una sola toma (daño, alertas) les vendrían bien 2 o 3 variantes.
- **Regenerar:** el script de síntesis no quedó en el proyecto. Los sonidos se reemplazan directamente en la `SoundLibrary`.
