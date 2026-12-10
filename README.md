# RiftDeck

RiftDeck es un prototipo de roguelike táctico de cartas para **dos jugadores en
el mismo dispositivo**. Los jugadores comparten el teléfono y se lo pasan entre
turnos; no hay una modalidad en línea.

| Dato | Valor |
|---|---|
| Motor | Unity **6000.6.7f1** |
| Plataforma objetivo | Android, orientación horizontal |
| Resolución de referencia visual | 640 × 360, arte pixel art |
| Escena inicial | `Assets/Scenes/Menu.unity` |
| Entrada de UI | Input System (`InputSystemUIInputModule`) |

El proyecto está en desarrollo: las cifras de cartas, enemigos, aumentos y
precios son valores de prototipo y todavía requieren balance.

## Abrir y ejecutar

1. Instala Unity Editor **6000.6.7f1** desde Unity Hub. Para compilar Android,
   instala también Android Build Support, Android SDK & NDK Tools y OpenJDK.
2. Abre el repositorio como proyecto Unity y espera a que Package Manager
   resuelva las dependencias de `Packages/manifest.json`.
3. Abre `Assets/Scenes/Menu.unity` y pulsa **Play**.
4. Para generar una build, selecciona Android en Build Profiles. Las escenas
   habilitadas están en `ProjectSettings/EditorBuildSettings.asset`; `Menu` es
   la primera.

Paquetes principales: Input System 1.20.1, Unity Ads 4.22.0, Unity IAP 5.6.2,
URP 17.6.0 y uGUI 2.6.0. Las versiones completas se mantienen en el manifiesto.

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

## Flujo de juego

1. **Menú**: iniciar una partida, abrir la tienda, consultar el perfil o cambiar
   la configuración.
2. **Modo**: elegir Duelo (4 rondas) o Partida rápida (1 ronda).
3. **Lobby**: prepara la partida local, genera una semilla compartida y muestra
   el primer enemigo antes de comenzar.
4. **Combate**: cada jugador recibe una mano de cinco cartas y dispone de seis
   puntos de maná por turno. Selecciona cartas, valida su coste y pulsa
   **JUGAR**; también puede pasar el turno.
5. **Pasa el dispositivo**: la pantalla cubre el combate, bloquea la interacción
   con la mano y espera a que el siguiente jugador pulse **ESTOY LISTO**.
6. **Resultados**: presenta los puntos acumulados por ronda, determina el
   ganador por puntuación total y entrega oro.

La semilla se comparte durante la preparación para que ambos jugadores usen el
mismo contexto de partida. La mano, puntuación, oro y opciones son locales al
dispositivo.

## Combate y arquitectura

El código separa el cálculo, el estado de partida y la presentación:

- `Assets/Scripts/Combate/CombatEngine.cs` es un servicio C# puro. Calcula
  `valorBase × multiplicadorDeResistencia` y redondea a entero con
  `MidpointRounding.AwayFromZero`.
- `CartaSO` contiene los datos de combate de una carta: identificador, nombre,
  coste, valor base, tipo de daño e ilustración.
- `ResistenciasData` guarda un multiplicador por tipo de daño. Los valores
  iniciales son neutrales (`1.0`); los enemigos pueden definir debilidades y
  resistencias.
- `ControladorCombate` conecta las cartas seleccionadas con el motor, valida
  el maná, suma puntos, actualiza el HUD y prepara el cambio de turno.
- `GestorPartida` es una clase C# sin dependencias de Unity. Mantiene el jugador
  activo, la ronda y la puntuación de los dos jugadores. La ronda avanza cuando
  ambos han terminado su turno.
- `ControladorTurnos`, `PasaDispositivo` y `ControladorFinPartida` coordinan la
  transición local y el paso a Resultados sin duplicar las reglas de combate.
- `CardView` y `ManoCartas` presentan las cartas y comunican la selección al
  controlador.

Los cuatro tipos de daño son **Cortante**, **Perforante**, **Impacto** y
**Elemental**. El enemigo también tiene vida visual; el puntaje de cada carta
se suma al total del jugador de esa ronda.

### Cartas, enemigos y efectos

Las referencias de datos se asignan desde el Inspector; el combate no carga
assets mediante rutas `Assets/...` en tiempo de ejecución. El catálogo inicial
incluye 13 cartas y los datos están en `Assets/Datos/Cartas/`. El enemigo se
elige desde los datos de `Assets/Datos/Enemigos/`, y sus multiplicadores
afectan el cálculo.

El prototipo incluye aumentos, cartas especiales y estados:

| Estado | Efecto |
|---|---|
| Escudo | Bloquea el daño durante el turno protegido. |
| Defensa mayor | Reduce el daño recibido; el Caballero puede recuperarse al llegar a cero y obtener esta defensa. |
| Vulnerable | Aumenta el daño recibido por el enemigo durante una duración limitada. |
| Quemadura | Aplica daño periódico al pasar turno, sin reducir la vida por debajo de cero. |
| Penitencia | Aumenta temporalmente el coste de las cartas afectadas de la mano. |

Los aumentos se agrupan por calidad:

| Calidad | Aumentos |
|---|---|
| Plata | Filo afilado, Mano grande, Alcancía |
| Oro | Golpe crítico, Maná rápido, Especialista, Todo o nada |
| Prismático | Arcanos mayores, Hechizos prohibidos, RAAWRMERICA!!, Póker |

Entre las cartas y mecánicas especiales hay arcanos que combinan sus efectos,
hechizos elementales, un Arsenal de armas y manos de póker. Los datos de cartas,
enemigos, estados y aumentos están separados en assets para poder ajustar el
prototipo desde Unity.

Para crear contenido:

- Cartas: **Create > RiftDeck > Combate > Carta**; configura coste, daño, tipo e
  ilustración y añade la referencia al catálogo de `MazoInicializador` en la
  escena Combate.
- Resistencias: **Create > RiftDeck > Combate > Resistencias**; establece un
  multiplicador para cada `TipoDano`.
- Aumentos: crea un asset `DatosAumento` y añade sus datos al catálogo usado
  por la pantalla de aumentos.
- Cosméticos: crea datos `DatosCosmetico` y añádelos al catálogo de Tienda.

## Pantallas

| Escena | Función |
|---|---|
| `Menu` | Entrada al juego, accesos a Tienda, Perfil, Configuración y Créditos. |
| `Modo` | Duelo de cuatro rondas o partida rápida de una ronda. |
| `Lobby` | Preparación del duelo local, semilla y enemigo inicial. |
| `Combate` | Cartas, maná, HUD, enemigo y turnos. |
| `Resultados` | Ganador, puntuación por ronda, recompensa y revancha. |
| `Tienda` | Cosméticos comprados con oro y opción para quitar anuncios. |
| `Perfil` | Estadísticas locales y duelos recientes. |
| `Configuracion` | Sonido, vibración, calidad, velocidad, nombres y borrado de progreso. |
| `Creditos` | Créditos del equipo y de los recursos usados. |

![Menú principal](Docs/capturas/menu.png)
![Selección de modo](Docs/capturas/modo.png)
![Lobby](Docs/capturas/lobby.png)
![Combate](Docs/capturas/combate.png)
![Pantalla de cambio de dispositivo](Docs/capturas/pasa_dispositivo.png)
![Tienda](Docs/capturas/tienda.png)
![Resultados](Docs/capturas/resultados.png)

## Monetización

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

## Entrada y guardado

- El proyecto usa el **Input System**; `ProjectSettings` tiene activo el nuevo
  sistema de entrada.
- `UIInputModuleBootstrap` asegura un único `EventSystem` con
  `InputSystemUIInputModule` durante la ejecución, incluso cuando una UI de
  terceros crea otro sistema.
- El oro, los cosméticos, los nombres, las opciones y el estado local de compra
  se guardan en `PlayerPrefs`; no se requiere una cuenta para jugar.
- **Borrar progreso** conserva los ajustes y los nombres, y borra el oro y los
  cosméticos locales. No debe confundirse con restaurar compras de la tienda.

## Estructura del proyecto

```text
Assets/
  Datos/                 Cartas, enemigos, estados, aumentos y cosméticos
  Resources/
    Cosmeticos/          Catálogo global; dorsos, tapetes y efectos equipados se aplican en combate
  Scenes/                Las nueve escenas incluidas en Build Settings
  Scripts/
    Combate/             Datos y motor de combate, mazo y controlador
    Monetization/        Unity Ads e integración de Unity IAP
    Partida/             Estado, turnos y final de partida
    UI/                  Pantallas, cartas visuales, tienda y entrada
  Art/Terceros/          Recursos gráficos de terceros
Packages/
  manifest.json          Dependencias del proyecto
ProjectSettings/
  EditorBuildSettings.asset
  ProjectSettings.asset
Docs/capturas/           Capturas de las pantallas y mecánicas
```

## Pruebas recomendadas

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

## Recursos y licencias

Parte del arte procede de paquetes de terceros. Revisa las licencias y
atribuciones correspondientes antes de redistribuir el proyecto o sus recursos
por separado.
