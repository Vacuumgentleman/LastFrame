# Last Frame · paquete para itch.io

Todo lo necesario para la página https://itch.io/game/edit/5443318, en el orden en que aparece en el editor de itch.io.

| Carpeta | Qué hay |
|---|---|
| `1 Portada y banner` | Portada 630×500 (Cover image) y banner 960×400 (va en Edit theme) |
| `2 Capturas` | 6 capturas reales del juego a 1920×1080, numeradas en el orden sugerido |
| `3 Arte extra` | Logo, Ollie a color y una tira de sus animaciones (para el texto o redes) |
| `4 Textos` | La descripción en HTML y una vista previa de cómo queda la página |

---

## 1. Edit game (pestaña principal)

| Campo de itch.io | Qué poner |
|---|---|
| **Title** | Last Frame |
| **Project URL** | thevacuumgentleman.itch.io/last-frame (ya existe, no cambiar: el GDD enlaza aquí) |
| **Short description or tagline** | Una caricatura de los 80 contra su copia hecha por IA. Sigilo con tinta y corrector. |
| **Classification** | Games |
| **Kind of project** | HTML (se juega en el navegador) |
| **Release status** | In development |
| **Pricing** | No payments, o "Donate" si quieren activar el pago voluntario del GDD (fase 1) |
| **Uploads** | El .zip del build WebGL, marcado "This file will be played in the browser" |

### Embed options (después de subir el build)
- **Viewport dimensions:** 1280 × 720 (la pantalla mínima del GDD).
- **Fullscreen button:** activado.
- **Mobile friendly:** desactivado (necesita teclado y ratón).
- **Automatically start on page load:** desactivado.

### Details
| Campo | Qué poner |
|---|---|
| **Genre** | Action (itch.io no tiene "Stealth" como género; va en las etiquetas) |
| **Tags** (máx. 10) | stealth, cartoon, hand-drawn, top-down, unity, short, singleplayer, retro, 3d, spanish |
| **AI generation disclosure** | Sí. Gráficos: solo el diseño de El Reemplazo, el jefe final, a propósito porque es la copia hecha por IA de Ollie. Todo lo demás lo hizo el equipo o viene de paquetes con licencia |
| **App store links** | Nada |
| **Custom noun** | Nada |

### Metadata
| Campo | Qué poner |
|---|---|
| **Languages** | Spanish |
| **Inputs** | Keyboard, Mouse |
| **Accessibility** | Nada por ahora |
| **Links** | GDD: https://dannieludens.github.io/last-frame-gdd/ |

### Description
1. Abre `4 Textos/descripcion_itchio.html` con el Bloc de notas y copia todo.
2. En el editor de la descripción de itch.io, activa el modo HTML con el botón `</>`, si aparece, y pega.
3. Si no hay modo HTML: abre `4 Textos/vista_previa_itchio.html` en el navegador, selecciona el texto de la descripción y pégalo en el editor. Se conservan los títulos, las listas y las negritas.

### Cover image
`1 Portada y banner/portada_630x500.png`

### Screenshots
Súbelas en este orden (itch.io muestra primero la primera):
1. `01_set1_oficinas_sigilo.png`: Ollie escondida mientras un guardia vigila.
2. `05_set5_el_reemplazo.png`: cara a cara con el jefe.
3. `04_set4_estudio_sonido.png`: el cono de visión en el pasillo de luz.
4. `02_set2_plato_b.png`
5. `03_set3_almacen_jardin.png`
6. `06_set5_archivo.png`

### Visibility & access
Déjalo en **Draft** hasta revisar la página. Luego pásalo a **Public**.

---

## 2. Edit theme (en la página del juego, botón "Edit theme")

Paleta del GDD:

| Opción | Color |
|---|---|
| Background (fondo de la página) | `#251E23` café tinta |
| Background 2 (fondo del contenido) | `#302A38` ciruela oscura |
| Text | `#F1DFC0` marfil |
| Link | `#D5A34F` mostaza |
| Button | `#D5A34F` mostaza |
| Banner | `1 Portada y banner/banner_960x400.png` |
| Layout | Columna con las capturas a la derecha ("Wide" o el que deje las capturas al lado) |

**Fuentes:** el GDD usa Caprasimo (títulos) y DynaPuff (botones). Si el editor de itch.io no las ofrece, usa una redondeada y legible para el texto.

---

## 3. Antes de publicar
- [ ] El build WebGL abre y se juega dentro de la página.
- [ ] La pantalla completa funciona.
- [ ] La descripción se ve con títulos y listas, no como HTML crudo.
- [ ] La portada y el banner se ven bien en la página pública y en la portada de itch.io.
- [ ] El enlace al GDD funciona.

*Nota: el GDD web todavía dice que los sets salen en orden aleatorio, que los enemigos se hicieron con IA y tiene los roles anteriores. La página de itch.io ya está corregida; conviene actualizar el GDD también.*
