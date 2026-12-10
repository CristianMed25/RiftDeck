<div align="center">

<img src="Docs/capturas/splash.png" alt="RiftDeck" width="100%" />

# RiftDeck

### _Misma suerte. Mejor estrategia._

**Roguelike táctico de cartas · Duelo 1 vs 1 · Android 8.0+**

![Unity](https://img.shields.io/badge/Unity-6000.6.7f1-1B1033?style=for-the-badge&logo=unity&logoColor=white)
![Android](https://img.shields.io/badge/Android-8.0%2B-6C4DF6?style=for-the-badge&logo=android&logoColor=white)
![Firebase](https://img.shields.io/badge/En%20l%C3%ADnea-Firebase-FFC83D?style=for-the-badge&logo=firebase&logoColor=1B1033)
![Modos](https://img.shields.io/badge/Modos-Solo%20·%20Local%20·%20En%20l%C3%ADnea-FF5C8A?style=for-the-badge)

**Proyecto Final · Grupo 9 · Universidad Nacional de Colombia**

</div>

---

## 🎮 ¿Qué es RiftDeck?

RiftDeck es un prototipo de **roguelike táctico de cartas** para Android donde dos
jugadores reciben **la misma suerte**: la misma semilla, los mismos enemigos, el
mismo mazo y las mismas ofertas. Cada uno pelea contra su propia copia del enemigo
de cada piso, y **gana quien juega mejor la misma mano**. Nada depende de la fortuna
del reparto: todo está en la decisión.

Hay tres formas de jugar:

- **🧍 Solo** — contra la máquina y tu récord.
- **🤝 Local** — dos jugadores, un teléfono, pasándoselo entre turnos.
- **🌐 En línea** — dos teléfonos se emparejan por internet (Firebase) y juegan a la vez.

> El proyecto está en desarrollo: las cifras de cartas, enemigos, aumentos y
> precios son valores de prototipo y todavía requieren balance.

---

## ✨ Propuesta de valor

| | |
|---|---|
| 🎲 **Semilla compartida** | Mismos enemigos, mazo y ofertas para ambos jugadores. |
| ⚔️ **Duelo 1 vs 1** | En un teléfono (Local) o entre dos (En línea). |
| 🂠 **Sabotajes ocultos** | Trampas boca abajo en el lado del rival, con respuestas. |
| 🔥 **Daños y resistencias** | 9 tipos de daño y _counter-play_, no solo multiplicar números. |
| ⏱️ **Partidas cortas** | Rápida ≈5 min · Escala ≈20 min. |
| 🤝 **Fair play** | Ninguna compra da ventaja dentro del juego. |

---

## 📋 Ficha técnica

| Dato | Valor |
|---|---|
| Motor | Unity **6000.6.7f1** |
| Plataforma objetivo | Android 8.0+, orientación horizontal |
| Resolución de referencia | 640 × 360, arte pixel art |
| Escena inicial | `Assets/Scenes/Menu.unity` |
| Entrada de UI | Input System (`InputSystemUIInputModule`) |
| Multijugador | Solo, Local (mismo dispositivo) y En línea |
| Backend en línea | Firebase (Realtime Database + Auth anónima) |

---

## 🚀 Abrir y ejecutar

1. Instala Unity Editor **6000.6.7f1** desde Unity Hub. Para compilar Android,
   instala también Android Build Support, Android SDK & NDK Tools y OpenJDK.
2. Abre el repositorio como proyecto Unity y espera a que Package Manager
   resuelva las dependencias de `Packages/manifest.json`.
3. Abre `Assets/Scenes/Menu.unity` y pulsa **Play**.
4. Para generar una build, selecciona Android en Build Profiles. Las escenas
   habilitadas están en `ProjectSettings/EditorBuildSettings.asset`; `Menu` es
   la primera.

Paquetes principales: Input System 1.20.1, Unity Ads 4.22.0, Unity IAP 5.6.2,
URP 17.6.0, uGUI 2.6.0, el SDK de **Firebase** (Auth + Realtime Database) y
Multiplayer Play Mode 2.1.0 (para probar dos clientes en el Editor). Las versiones
completas se mantienen en el manifiesto.

### Requisitos del modo en línea

- `Assets/google-services.json` con la configuración del proyecto Firebase
  (incluido en el repo; reemplázalo si usas otro proyecto).
- El símbolo de compilación **`FIREBASE_ENABLED`** en Android (Player > Scripting
  Define Symbols). Sin él, la capa de red usa un stub inerte y el juego compila igual.
- **Target API Level 35** (lo exigen las librerías de AndroidX que trae Firebase).
- En la consola de Firebase: **Realtime Database** creada y **Authentication** con
  el proveedor **Anónimo** habilitado.

### Comprobación de compilación C#

El proyecto contiene los archivos de solución generados por Unity. Con el SDK
de .NET disponible:

```powershell
dotnet restore Assembly-CSharp.csproj
dotnet build Assembly-CSharp.csproj --no-restore
```

La ejecución principal y la validación visual deben hacerse también desde el
Editor de Unity o en un dispositivo; la compilación .NET no sustituye Play
Mode ni una build Android.

---

## 🕹️ Flujo de juego

1. **Menú**: iniciar una partida, jugar en línea, abrir la tienda, consultar el
   perfil o cambiar la configuración.
2. **Modo**: elegir con quién juegas —**Solo** (contra la máquina), **Local** (dos
   en el mismo teléfono) o **En línea**— y la progresión: **Partida rápida** (1
   enemigo) o **Escala** (4 pisos: Normal → Medio → Élite → Jefe).
3. **Buscar** (solo en línea): escribe tu **nombre** y pulsa **BUSCAR PARTIDA**; el
   servicio empareja tu teléfono con otro que esté buscando y salta al Lobby con la
   sesión compartida.
4. **Lobby**: genera —o lee, en línea— una semilla compartida y muestra el enemigo
   del primer piso. En línea, ambos jugadores arrancan a la vez.
5. **Combate**: cada jugador pelea contra **su propia copia** del enemigo del piso.
   En **Local** se pasa el teléfono por turnos; **en línea** las jugadas se
   sincronizan por Firebase y cada quien juega desde su dispositivo.
6. **Pasa el dispositivo** (solo Local): tapa la pantalla hasta que el siguiente
   jugador pulse **ESTOY LISTO**.
7. **Resultados**: suma los puntos de todos los pisos y declara al ganador.

La semilla maestra se divide en flujos separados (`ModoPartida.Flujo`) para que
una decisión no cambie el resto: enemigos, mazos y sabotajes tienen su propio
generador.

---

## 🌐 Multijugador en línea

El modo en línea está **desacoplado del combate** detrás de una interfaz
(`Assets/Scripts/Red/`):

| Pieza | Qué hace |
|---|---|
| `IServicioRed.cs` | La costura: buscar partida, cancelar, enviar/recibir acciones y eventos (emparejado, rival sale, desconectado). El resto del juego no conoce Firebase. |
| `ServicioRedFirebase.cs` | Implementación con Firebase. Auth anónima para los permisos y un **id de emparejamiento aleatorio por sesión** (así dos clientes en el mismo equipo son jugadores distintos). Empareja por una transacción sobre un nodo de espera y abre la partida en `partidas/{id}`. Va bajo `#if FIREBASE_ENABLED`; sin el símbolo queda un stub inerte. |
| `SesionOnline.cs` | Estado compartido de la sesión (semilla, rondas, nombres, quién es autoridad): puente entre la sala de Firebase y el flujo existente. |

El emparejamiento es aleatorio: el primero en buscar queda esperando y el segundo
entra a su sala. El host genera la semilla y la publica; ambos leen la misma, así
que el contenido (enemigos, mazos) es idéntico en los dos teléfonos. El nombre que
el jugador escribe en **Buscar** viaja en la sala y se muestra en el Lobby y el HUD.

> **Probar sin dos teléfonos:** **Multiplayer Play Mode** (Window > Multiplayer) o un
> build más el Editor. En redes que bloqueen Firebase, usa datos móviles o una VPN.

---

## ⚔️ Combate y arquitectura

| Pieza | Qué hace |
|---|---|
| `Combate/Motor/MotorDano.cs` | Cálculo puro (asmdef `RiftDeck.Motor`, sin Unity). Fórmula por golpe: `Daño = redondear(B × C × F × R × X × A × D × K)`, con absorción, inmunidad, imperil, marcas, reacciones, fusión, defensas planas, tope de jefe y daño por turno. |
| `Combate/Motor/CatalogoElementos.cs` | 3 físicos, 6 elementos del núcleo y 9 compuestos activos con sus efectos. |
| `Combate/Enfrentamiento.cs` | Estado de un jugador contra su enemigo: vida de los dos, estados, cadena, maná, mazo, descarte y sabotajes recibidos. |
| `Combate/ModeloMana.cs` | En el turno N da N de maná (tope 10). Lo que sobra va a una reserva de 3 que se gasta después. |
| `Combate/ControladorCombate*.cs` | Turnos, jugadas, puntaje, estados, turno del enemigo y sabotajes. Usa `GestorPartida` sin modificarlo. |
| `UI/SecuenciaEnemigos.cs` | Pisos de cada modo; el enemigo de cada piso sale al azar de sus opciones. |
| `UI/PantallaSabotaje.cs` | Ventana de sabotaje colocado, activado y respuesta (pantalla 7 del mockup). |

Las pruebas del motor están en `Assets/Tests/EditMode` (42 casos): **Window >
General > Test Runner > EditMode > Run All**.

### 🔥 Tipos de daño

| Familia | Tipos |
|---|---|
| Físicos | Cortante, Perforante, Impacto |
| Elementos | Fuego, Hielo, Rayo, Toxina, Luz, Oscuridad |

Las resistencias van en **porcentaje**: negativo es DÉBIL, 0 es NORMAL, positivo
es RESISTE, 100 % o más es INMUNE, y algunos enemigos ABSORBEN un elemento (el
golpe los cura y corta la cadena). Cada elemento tiene un 40 % de aplicar su
estado base (Fuego → Quemadura, Hielo → Congelado, Toxina → Veneno, Luz →
Ceguera, Oscuridad → Maldición).

### 🧪 Compuestos

Dos cartas de elementos distintos seguidas forman un **compuesto**:

| Compuesto | Receta | Efecto |
|---|---|---|
| Explosivo | Fuego + Hielo | Carga explosiva; a la 3.ª detona por el 20 % de la vida |
| Radiactivo | Fuego + Rayo | Confusión |
| Gas | Fuego + Toxina | Veneno 3 turnos |
| Magnético | Hielo + Rayo | Quita todas las defensas |
| Viral | Hielo + Toxina | +50 % de daño recibido por carga |
| Corrosivo | Rayo + Toxina | −25 % de defensa física por carga |
| Radiante | Fuego + Luz | Quita una defensa |
| Destello | Rayo + Luz | Ceguera |
| Eclipse | Luz + Oscuridad | Ignora la resistencia y la absorción |

### 🏆 Puntaje por piso (provisional)

- Daño útil hecho, más el 25 % del sobrante.
- Bono por matar: Normal 40, Medio 80, Élite 120, Jefe 200, y +10 por cada turno sobrante.
- Estilo: +3 por golpear una debilidad, +5 por reacción o fusión, +10 por una cadena de 4 eslabones o más.
- Cada enemigo tiene un límite de 8 turnos (12 el jefe). El jugador tiene 30 PV;
  si llega a 0 queda noqueado en ese piso. Entre pisos recupera 10 PV.

### 🎯 Velocidades y sabotaje

| Velocidad | Regla |
|---|---|
| Lenta | Se pone en la zona y se resuelve con JUGAR. |
| Rápida | Además sirve para responder a un sabotaje. |
| Ráfaga | Se resuelve al tocarla; no suma eslabón ni activa sabotajes. |

Los sabotajes se colocan **boca abajo en el lado del rival** y se pagan con la
**reserva**. Cada jugador puede tener 2 boca abajo y colocar 1 por turno. El
rival ve cuántos tiene, pero no cuáles. Cuando se activa uno, el juego se
detiene y el rival puede responder con **una** carta Rápida.

| Sabotaje | Se activa cuando el rival… | Efecto |
|---|---|---|
| Cebo elemental | juega el elemento elegido | Su enemigo absorbe ese elemento este turno |
| Niebla | empieza su turno | Oculta las resistencias de su enemigo ese turno |
| Rompecadenas | llega a 3 eslabones | Su cadena vuelve a ×1.0 |
| Impuesto | gasta reserva | Pierde 1 de reserva más |
| Escudo prestado | juega una carta Lenta de costo 4+ | Su enemigo gana Barrera |
| Pánico | pasa sin jugar | Su próximo turno empieza con 1 de maná menos |

Respuestas: **Disipar** (Rápida, anula el sabotaje), **Reflejo** (Rápida, lo
devuelve boca abajo a quien lo puso) y **Previsión** (Ráfaga, muestra tus
sabotajes en el lado del rival). El mazo de cada jugador lleva 3 sabotajes al
azar y las 3 respuestas.

### 👾 Enemigos y estados

| Enemigo | Nivel | Vida | Rasgo |
|---|---|---|---|
| Diablillo / Engendro | Normal | 70 / 80 | — |
| Gólem de hielo / de magma | Medio | 160 / 180 | Resisten su elemento al 100 % |
| Espectro | Élite | 250 | Absorbe Fuego |
| Caballero | Jefe | 220 | Bloquea el 50 % de las veces, absorbe Luz, se levanta una vez ("¡NO CAE!") y lanza Penitencia al 50 % de vida |

| Estado | Efecto |
|---|---|
| Escudo | Anula el daño de ese turno. |
| Defensa mayor | Recibe la mitad del daño. |
| Congelado (Vulnerable) | Recibe +25 % de daño. |
| Quemadura / Veneno | Pierde el 5 % / 4 % de su vida al pasar turno; nunca lo mata. |
| Ceguera / Confusión | Su próximo ataque tiene 50 % de fallar. |
| Corrosión, Viral, Maldición | Bajan su defensa o resistencias por cargas o turnos. |
| Carga explosiva | A la 3.ª carga detona por el 20 % de su vida máxima. |
| Barrera | Anula el siguiente golpe. |
| Penitencia | +1 de costo a las cartas de la mano hasta jugarlas. |

### 🃏 Aumentos y cartas especiales

> Los scripts de aumentos, arcanos, hechizos prohibidos, Arsenal y póker siguen en
> el proyecto, pero **todavía no están conectados** al combate nuevo.

Los aumentos se agrupan por calidad:

| Calidad | Aumentos |
|---|---|
| 🥈 Plata | Filo afilado, Mano grande, Alcancía |
| 🥇 Oro | Golpe crítico, Maná rápido, Especialista, Todo o nada |
| 💠 Prismático | Arcanos mayores, Hechizos prohibidos, RAAWRMERICA!!, Póker |

Entre las cartas y mecánicas especiales hay arcanos que combinan sus efectos,
hechizos elementales, un Arsenal de armas y manos de póker. Los datos de cartas,
enemigos, estados y aumentos están separados en assets para poder ajustar el
prototipo desde Unity.

Para crear contenido:

- **Cartas**: **Create > RiftDeck > Combate > Carta**; configura costo, daño, tipo,
  elementos extra, velocidad y categoría (ataque, sabotaje o respuesta). Las de
  ataque van al catálogo de `MazoInicializador`; las de sabotaje y respuesta, a
  las listas de `ControladorCombate` en la escena Combate.
- **Enemigos**: assets `DatosEnemigo` en `Assets/Datos/Enemigos/` (vida, ataque,
  límite de turnos, resistencias en porcentaje y absorciones). Se agregan a un
  piso de `Assets/Datos/SecuenciaRapida.asset` o `SecuenciaEscala.asset`.
- **Aumentos**: crea un asset `DatosAumento` y añade sus datos al catálogo usado
  por la pantalla de aumentos.
- **Cosméticos**: crea datos `DatosCosmetico` y añádelos al catálogo de Tienda.

---

## 🖼️ Pantallas

| Escena | Función |
|---|---|
| `Menu` | Entrada al juego, acceso a **Jugar online**, Tienda, Perfil, Configuración y Créditos. |
| `Modo` | Con quién juegas (Solo / Local / En línea) y la progresión (rápida o escala). |
| `Buscar` | Matchmaking en línea: nombre del jugador, buscar partida y emparejar dos teléfonos. |
| `Lobby` | Preparación del duelo (local u online), semilla y enemigo inicial. |
| `Combate` | Cartas, maná, HUD, enemigo y turnos; en línea sincroniza las jugadas. |
| `Resultados` | Ganador, puntuación por ronda, recompensa y revancha. |
| `Tienda` | Cosméticos comprados con oro y opción para quitar anuncios. |
| `Perfil` | Estadísticas locales y duelos recientes. |
| `Configuracion` | Sonido, vibración, calidad, velocidad, nombres y borrado de progreso. |
| `Creditos` | Créditos del equipo y de los recursos usados. |

<div align="center">

<table>
  <tr>
    <td width="33%"><img src="Docs/capturas/menu.png" alt="Menú" /><br/><sub><b>Menú principal</b></sub></td>
    <td width="33%"><img src="Docs/capturas/modo.png" alt="Modo" /><br/><sub><b>Selección de modo</b></sub></td>
    <td width="33%"><img src="Docs/capturas/lobby.png" alt="Lobby" /><br/><sub><b>Lobby</b></sub></td>
  </tr>
  <tr>
    <td width="33%"><img src="Docs/capturas/combate.png" alt="Combate" /><br/><sub><b>Combate</b></sub></td>
    <td width="33%"><img src="Docs/capturas/pasa_dispositivo.png" alt="Pasa el dispositivo" /><br/><sub><b>Pasa el dispositivo</b></sub></td>
    <td width="33%"><img src="Docs/capturas/resultados.png" alt="Resultados" /><br/><sub><b>Resultados</b></sub></td>
  </tr>
  <tr>
    <td width="33%"><img src="Docs/capturas/tienda.png" alt="Tienda" /><br/><sub><b>Tienda</b></sub></td>
    <td width="33%"><img src="Docs/capturas/perfil.png" alt="Perfil" /><br/><sub><b>Perfil</b></sub></td>
    <td width="33%"><img src="Docs/capturas/config.png" alt="Configuración" /><br/><sub><b>Configuración</b></sub></td>
  </tr>
</table>

</div>

---

## 💰 Monetización

La monetización actual tiene dos componentes: anuncios con Unity Ads y una
compra no consumible para quitarlos.

### Unity Ads

La configuración Android actual de `MonetizacionManager` es:

| Campo | Valor predeterminado |
|---|---|
| Game ID | `800497147` |
| Banner Placement ID | `BP_Banner_Android` |
| Rewarded Placement ID | `BP_Rewarded_Android` |

Los nombres de los placements deben coincidir exactamente con los creados en
Unity Ads Dashboard para ese Game ID. El Game ID de iOS está vacío: antes de
habilitar anuncios en iOS hay que configurarlo junto con sus placements.

`modoPrueba` está activado en los valores predeterminados del manager. La
recompensa del anuncio de Resultados solo se concede al completarse el vídeo;
si el jugador ya compró quitar anuncios, la duplicación de oro se concede sin
mostrar vídeo. Una configuración de placement inválida se registra en la
consola y no se reintenta como si fuera un fallo temporal.

### Compra para quitar anuncios

- SKU: `riftdeck_remove_ads`, tipo **Non-Consumable**.
- La compra se procesa mediante Unity IAP 5 y la tienda predeterminada de la
  plataforma. El producto y su precio deben existir y estar configurados en la
  tienda correspondiente.
- Una compra activa `SinAnuncios`, oculta el banner y se guarda localmente.
  La restauración de compras está disponible en Android e iOS.
- En producción, el botón de Tienda muestra **RESTAURAR**. En el Editor muestra
  **Restablecer Anuncios**, abre una confirmación y limpia el estado local al
  confirmar.

`iniciarConAnunciosEnPruebas` está activado por defecto en el Editor y en
Development Builds: fuerza el inicio con anuncios y evita que una compra previa
o su recibo se reaplique automáticamente durante las pruebas. Las compras
iniciadas en esa sesión sí pueden activar el modo sin anuncios. El reset también
se puede ejecutar desde el menú contextual del componente `Tienda`:
**Pruebas > Resetear compra eliminar anuncios**.

`AreaSegura` reserva 55 px en la parte inferior en todas las escenas con UI. La
reserva no cambia al comprar o resetear anuncios, para que el contenido no salte
de posición.

---

## 💾 Entrada y guardado

- El proyecto usa el **Input System**; `ProjectSettings` tiene activo el nuevo
  sistema de entrada.
- `UIInputModuleBootstrap` asegura un único `EventSystem` con
  `InputSystemUIInputModule` durante la ejecución, incluso cuando una UI de
  terceros crea otro sistema.
- El oro, los cosméticos, los nombres, las opciones y el estado local de compra
  se guardan en `PlayerPrefs`; no se requiere una cuenta para jugar.
- **Borrar progreso** conserva los ajustes y los nombres, y borra el oro y los
  cosméticos locales. No debe confundirse con restaurar compras de la tienda.

---

## 📁 Estructura del proyecto

```text
Assets/
  Datos/                 Cartas, enemigos, estados, aumentos y cosméticos
  Scenes/                Las diez escenas de Build Settings (incluye Buscar, online)
  Scripts/
    Combate/             Datos y motor de combate, mazo y controlador
    Monetization/        Unity Ads e integración de Unity IAP
    Partida/             Estado, turnos y final de partida
    Red/                 Capa de red: matchmaking y sesión en línea (Firebase)
    UI/                  Pantallas, cartas visuales, tienda y entrada
  Firebase/              SDK de Firebase (Auth + Realtime Database)
  google-services.json   Configuración del proyecto Firebase
  Art/Terceros/          Recursos gráficos de terceros
Packages/
  manifest.json          Dependencias del proyecto
ProjectSettings/
  EditorBuildSettings.asset
  ProjectSettings.asset
Docs/
  capturas/              Capturas de las pantallas y mecánicas
  RiftDeck_Poster_A1.pdf, RiftDeck_Presentacion.pdf, RiftDeck_Reporte_IEEE.pdf
```

---

## ✅ Pruebas recomendadas

1. Desde `Menu`, iniciar Duelo y completar turnos de ambos jugadores. Confirmar
   que la mano queda bloqueada mientras está visible **Pasa el dispositivo**.
2. Seleccionar cartas cuyo tipo tenga resistencia o debilidad y comprobar el
   puntaje, el maná restante y el HUD.
3. Terminar una partida y verificar el oro en Resultados. Probar **DUPLICAR ORO**
   en una plataforma que tenga disponible el placement recompensado.
4. En Editor, abrir Tienda, pulsar **Restablecer Anuncios** y probar ambos
   botones del modal. Cancelar no debe cambiar el estado; confirmar debe limpiar
   la compra local y habilitar de nuevo los anuncios.
5. En una build Android de prueba, verificar los IDs de Unity Ads y el producto
   IAP en los entornos de prueba de las tiendas. El Editor no sustituye las
   pruebas de compra/restauración en dispositivos.
6. Probar una cantidad alta de oro y comprobar que el número se autoajusta sin
   tocar el icono ni el borde del indicador.
7. En línea: con dos clientes (Multiplayer Play Mode o build + Editor), escribir un
   nombre, pulsar **BUSCAR PARTIDA** en ambos y confirmar que se emparejan, entran
   al Lobby con la **misma semilla** y el mismo enemigo, y que el nombre aparece.

---

## 📜 Recursos y licencias

Parte del arte procede de paquetes de terceros. Revisa las licencias y
atribuciones correspondientes antes de redistribuir el proyecto o sus recursos
por separado.

---

## 👥 Equipo

**Grupo 9** — Desarrollo de Aplicaciones para Dispositivos Móviles
Universidad Nacional de Colombia · Diciembre de 2026

- Stiven Aguirre Granada
- Sergio Alejandro Reita Serrano
- Cristian Javier Medina Barrios

<div align="center">

_Misma suerte. Mejor estrategia._

</div>
