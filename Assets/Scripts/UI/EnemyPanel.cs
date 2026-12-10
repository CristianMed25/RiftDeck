using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace RiftDeck.UI
{
    /// <summary>
    /// Enemigo al centro: nombre, nivel, botón "?" con las resistencias, sprite animado
    /// y barra de vida. También hace las reacciones: sacudida y número al recibir daño,
    /// bloqueo, ataque, muerte y entrada del siguiente enemigo, y muestra sus buffs y debuffs
    /// (flechas que suben o bajan, curación y la fila de íconos con su explicación).
    /// </summary>
    public class EnemyPanel : MonoBehaviour
    {
        static readonly CultureInfo Colombia = CultureInfo.GetCultureInfo("es-CO");
        static readonly Color ColorGolpe = new Color(1f, 0.55f, 0.6f);
        // desde cuánto daño el número llega más grande y sacude más (provisional)
        const int GolpeMedio = 300;
        const int GolpeFuerte = 800;

        [SerializeField] TMP_Text nombre;
        [SerializeField] TMP_Text nivel;
        [SerializeField] TMP_Text estado;
        [SerializeField] UnityEngine.UI.Image sprite;
        [SerializeField] RectTransform sombra;
        [SerializeField] AnimacionSprites animacion;
        [SerializeField] UnityEngine.UI.Button botonResistencias;
        [SerializeField] GameObject panelResistencias;
        [Tooltip("Celdas con hijos Icono, Valor y Texto, en el orden de TiposDano")]
        [SerializeField] Transform rejillaResistencias;
        [SerializeField] UnityEngine.UI.Image barraVida;
        [SerializeField] TMP_Text textoVida;
        [Tooltip("Texto apagado que se clona para cada número de daño")]
        [SerializeField] TMP_Text numeroFlotante;
        [Header("Buffs y debuffs")]
        [Tooltip("Fila de íconos bajo el enemigo; la plantilla va apagada adentro")]
        [SerializeField] RectTransform filaEstados;
        [SerializeField] IconoEstado plantillaEstado;
        [SerializeField] RectTransform tooltip;
        [SerializeField] TMP_Text tooltipTitulo;
        [SerializeField] TMP_Text tooltipTexto;
        [SerializeField] TMP_Text tooltipDuracion;
        [Tooltip("Cuadros de Spire of Ash a 20 fps: flechas que suben, que bajan y cruces verdes")]
        [SerializeField] Sprite[] efectoBuff;
        [SerializeField] Sprite[] efectoDebuff;
        [SerializeField] Sprite[] efectoCurar;

        Vector2 posicionSprite;

        /// <summary>Las flechas que bajan, para reusarlas sobre las cartas (Penitencia).</summary>
        public Sprite[] EfectoDebuff => efectoDebuff;

        void Awake()
        {
            panelResistencias.SetActive(false);
            botonResistencias.onClick.AddListener(() => panelResistencias.SetActive(!panelResistencias.activeSelf));
            // encima de la barra de vida y sus etiquetas (ahora crece hacia abajo con los estados)
            panelResistencias.transform.SetAsLastSibling();
            // el botón ? queda encima del panel (si no, el panel lo tapa y no se puede cerrar)
            botonResistencias.transform.SetAsLastSibling();
            // tocar el panel también lo cierra
            var cerrar = panelResistencias.GetComponent<UnityEngine.UI.Button>();
            if (cerrar == null) cerrar = panelResistencias.AddComponent<UnityEngine.UI.Button>();
            cerrar.transition = UnityEngine.UI.Selectable.Transition.None;
            cerrar.onClick.AddListener(() => panelResistencias.SetActive(false));
            posicionSprite = sprite.rectTransform.anchoredPosition;
            if (numeroFlotante != null) numeroFlotante.gameObject.SetActive(false);
            if (plantillaEstado != null) plantillaEstado.gameObject.SetActive(false);
            if (tooltip != null) tooltip.gameObject.SetActive(false);
            MostrarEscudo(false);
        }

        public void Mostrar(DatosEnemigo datos, TiposDano tipos)
        {
            if (datos == null)
            {
                Debug.LogError("EnemyPanel: falta asignar DatosEnemigo.", this);
                return;
            }
            if (!datos.TieneSpritePrincipal)
            {
                Debug.LogWarning($"EnemyPanel: '{datos.name}' no tiene cuadros de sprite en el primer clip.", this);
                return;
            }

            nombre.text = datos.nombre;
            (nivel.text, nivel.color) = datos.nivel switch
            {
                NivelEnemigo.Normal => ("Normal", PaletaUI.Menta),
                NivelEnemigo.Medio => ("Medio", PaletaUI.Oro),
                NivelEnemigo.Elite => ("Élite", PaletaUI.Rosa),
                _ => ("JEFE", PaletaUI.Rojo),
            };

            animacion.Cargar(datos.clips);
            var primero = datos.clips[0].cuadros[0];
            var tam = primero.rect.size * datos.escala;
            sprite.rectTransform.sizeDelta = tam;
            sprite.rectTransform.anchoredPosition = posicionSprite;
            sprite.color = Color.white;
            if (sombra != null) sombra.sizeDelta = new Vector2(Mathf.Round(tam.x * 0.6f), sombra.sizeDelta.y);

            if (rejillaResistencias != null && tipos != null)
            {
                for (int i = 0; i < rejillaResistencias.childCount; i++)
                {
                    var celda = rejillaResistencias.GetChild(i);
                    bool hay = i < tipos.tipos.Count;
                    celda.gameObject.SetActive(hay);
                    if (hay) Celda(celda, tipos.tipos[i], datos.Porcentaje(tipos.tipos[i].id), datos.Absorbe(tipos.tipos[i].id));
                }
            }
            MostrarEscudo(false);
        }

        /// <summary>
        /// Etiquetas de FFBE (§4.8): DÉBIL (&lt; 0), NORMAL (0), RESISTE (&gt; 0), INMUNE (≥ 100 %) y
        /// ABSORBE (cruz verde). Siempre ícono + color + texto (daltonismo).
        /// </summary>
        static void Celda(Transform celda, TiposDano.Tipo tipo, float pct, bool absorbe)
        {
            celda.Find("Icono").GetComponent<UnityEngine.UI.Image>().sprite = tipo.icono;
            var valor = celda.Find("Valor").GetComponent<TMP_Text>();
            var texto = celda.Find("Texto").GetComponent<TMP_Text>();
            Color color;
            if (absorbe) { valor.text = "+"; texto.text = "Absorbe"; color = PaletaUI.Menta; }
            else if (pct >= 100f) { valor.text = "x0"; texto.text = "Inmune"; color = PaletaUI.Rosa; }
            else
            {
                float m = 1f - Mathf.Max(-150f, pct) / 100f;
                valor.text = "x" + m.ToString("0.##", CultureInfo.InvariantCulture);
                texto.text = pct < 0 ? "Débil" : pct > 0 ? "Resiste" : "Normal";
                color = pct < 0 ? PaletaUI.Menta : pct > 0 ? PaletaUI.Rosa : PaletaUI.Suave;
            }
            valor.color = !absorbe && pct == 0 ? Color.white : absorbe ? PaletaUI.Rojo : color;
            texto.color = absorbe ? PaletaUI.Rojo : color;
        }

        TMP_Text textoEfectos;
        float altoBasePanel = -1;

        /// <summary>
        /// Resistencias efectivas (con los debuffs: Perforado, Electrocutado, Corrosión, Maldición)
        /// y, debajo de la rejilla, la lista de estados con sus turnos y la racha. El valor de una
        /// casilla que bajó por un debuff va en Oro.
        /// </summary>
        public void MostrarEfectos(DatosEnemigo datos, TiposDano tipos, System.Func<string, float> pctEfectivo, string efectos)
        {
            if (datos == null || panelResistencias == null) return;
            if (rejillaResistencias != null && tipos != null)
                for (int i = 0; i < rejillaResistencias.childCount && i < tipos.tipos.Count; i++)
                {
                    var t = tipos.tipos[i];
                    float base_ = datos.Porcentaje(t.id), ef = pctEfectivo(t.id);
                    var celda = rejillaResistencias.GetChild(i);
                    Celda(celda, t, ef, datos.Absorbe(t.id));
                    if (ef < base_ && !datos.Absorbe(t.id)) celda.Find("Valor").GetComponent<TMP_Text>().color = PaletaUI.Oro;
                }
            var rt = (RectTransform)panelResistencias.transform;
            if (altoBasePanel < 0) altoBasePanel = rt.sizeDelta.y;
            if (textoEfectos == null)
            {
                var molde = panelResistencias.transform.Find("Titulo").GetComponent<TMP_Text>();
                textoEfectos = Instantiate(molde, panelResistencias.transform);
                textoEfectos.name = "Efectos";
                textoEfectos.textWrappingMode = TextWrappingModes.Normal;
                textoEfectos.richText = true;
                textoEfectos.alignment = TextAlignmentOptions.TopLeft;
                textoEfectos.lineSpacing = 12;
                var r = textoEfectos.rectTransform;
                r.anchoredPosition = new Vector2(6, -altoBasePanel + 2);
                r.sizeDelta = new Vector2(rt.sizeDelta.x - 12, 8);
            }
            bool hay = !string.IsNullOrEmpty(efectos);
            textoEfectos.gameObject.SetActive(hay);
            textoEfectos.text = hay ? efectos : "";
            float alto = hay ? Mathf.Ceil(textoEfectos.GetPreferredValues(textoEfectos.text, rt.sizeDelta.x - 12, 0).y) : 0;
            textoEfectos.rectTransform.sizeDelta = new Vector2(rt.sizeDelta.x - 12, alto);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, altoBasePanel + (hay ? alto + 6 : 0));
        }

        /// <summary>Niebla (sabotaje): oculta las resistencias de este turno.</summary>
        public void OcultarResistencias(bool ocultas)
        {
            if (botonResistencias != null) botonResistencias.interactable = !ocultas;
            if (ocultas && panelResistencias != null) panelResistencias.SetActive(false);
            var t = botonResistencias != null ? botonResistencias.GetComponentInChildren<TMP_Text>() : null;
            if (t != null) t.text = ocultas ? "~" : "?";
        }

        public void MostrarVida(int actual, int maxima)
        {
            barraVida.fillAmount = Mathf.Clamp01((float)actual / maxima);
            textoVida.text = Mathf.Max(0, actual).ToString("N0", Colombia) + "/" + maxima.ToString("N0", Colombia);
        }

        TMP_Text textoIntencion;

        /// <summary>Intención del bicho (Fase 8): a la derecha de su nivel, en su color.</summary>
        public void MostrarIntencion(string texto, Color color)
        {
            if (nivel == null) return;
            if (textoIntencion == null)
            {
                var go = Instantiate(nivel.gameObject, nivel.transform.parent);
                go.name = "Intencion";
                textoIntencion = go.GetComponent<TMP_Text>();
                textoIntencion.alignment = TextAlignmentOptions.TopRight;
                textoIntencion.raycastTarget = false;
            }
            textoIntencion.text = texto ?? "";
            textoIntencion.color = color;
        }

        /// <summary>Aviso de que el enemigo anulará el daño del turno.</summary>
        public void MostrarEscudo(bool activo)
        {
            if (estado != null) estado.gameObject.SetActive(activo);
        }

        // ---------- Buffs y debuffs ----------

        readonly List<IconoEstado> iconos = new List<IconoEstado>();
        IconoEstado conTooltip;

        /// <summary>Dibuja la fila de estados; el que es nuevo entra con un salto.</summary>
        /// <summary>Máximo de íconos de estado a la vista (4 por fila, 4 filas a la izquierda del bicho).</summary>
        public const int MaxIconosEstado = 16;

        public void MostrarEstados(IReadOnlyList<EstadoActivo> estados, EstadoActivo nuevo = null)
        {
            if (filaEstados == null) return;
            // los buffs primero y, si no caben, se ven los primeros 16 (la lista del panel ? los tiene todos)
            if (estados.Count > MaxIconosEstado)
            {
                var l = new List<EstadoActivo>(estados);
                estados = l.GetRange(0, MaxIconosEstado);
            }
            while (iconos.Count < estados.Count)
            {
                var i = Instantiate(plantillaEstado, filaEstados);
                i.Panel = this;
                iconos.Add(i);
            }
            for (int k = 0; k < iconos.Count; k++)
            {
                bool hay = k < estados.Count;
                iconos[k].gameObject.SetActive(hay);
                if (!hay) continue;
                iconos[k].Mostrar(estados[k]);
                if (estados[k] == nuevo) StartCoroutine(iconos[k].Saltar());
            }
            if (conTooltip != null && (!conTooltip.gameObject.activeSelf)) OcultarTooltip(conTooltip);
            else if (conTooltip != null) MostrarTooltip(conTooltip);
        }

        public void MostrarTooltip(IconoEstado icono)
        {
            if (tooltip == null || icono.Estado == null) return;
            conTooltip = icono;
            var d = icono.Estado.datos;
            tooltipTitulo.text = (d.esBuff ? "Buff · " : "Debuff · ") + d.nombre;
            tooltipTitulo.color = d.esBuff ? PaletaUI.Menta : PaletaUI.Rosa;
            tooltipTexto.text = d.descripcion;
            tooltipDuracion.text = icono.Estado.Duracion;
            tooltip.gameObject.SetActive(true);
            tooltip.SetAsLastSibling();
            // alto según los textos, en píxeles enteros
            float alto = Alto(tooltipTexto), altoDuracion = Alto(tooltipDuracion);
            tooltip.sizeDelta = new Vector2(tooltip.sizeDelta.x, 6 + 8 + 4 + alto + 4 + altoDuracion + 6);
        }

        static float Alto(TMP_Text t)
        {
            t.ForceMeshUpdate();
            float alto = Mathf.Ceil(t.preferredHeight);
            t.rectTransform.sizeDelta = new Vector2(t.rectTransform.sizeDelta.x, alto);
            return alto;
        }

        public void OcultarTooltip(IconoEstado icono)
        {
            if (tooltip == null || conTooltip != icono) return;
            tooltip.gameObject.SetActive(false);
            conTooltip = null;
        }

        /// <summary>Flechas que suben (buff) o que bajan (debuff) sobre el enemigo.</summary>
        public IEnumerator Flechas(bool buff)
        {
            var cuadros = buff ? efectoBuff : efectoDebuff;
            if (cuadros == null || cuadros.Length == 0) yield break;
            yield return CuadrosSobreSprite(cuadros, 20f);
        }

        /// <summary>El nombre del estado nuevo sube desde el enemigo, en su color.</summary>
        public void Anunciar(DatosEstado estado)
        {
            // sale sobre la cabeza, para no tapar al enemigo
            if (numeroFlotante != null) StartCoroutine(Subir(estado.nombre.ToUpperInvariant(), estado.Color, 1.3f));
        }

        /// <summary>
        /// Lanza un estado a las cartas: animación de ataque, el nombre sube en su color y el
        /// enemigo se envuelve en ese color con las flechas que bajan.
        /// </summary>
        public IEnumerator Lanzar(DatosEstado estado)
        {
            animacion.Reproducir("ataque");
            Anunciar(estado);
            if (efectoDebuff != null && efectoDebuff.Length > 0) StartCoroutine(CuadrosSobreSprite(efectoDebuff, 20f, estado.Color));
            float duracion = Mathf.Max(0.7f, animacion.Duracion("ataque"));
            for (float t = 0; t < duracion; t += Time.deltaTime)
            {
                // late de a saltos (no un degradado suave): 3 destellos
                sprite.color = Mathf.FloorToInt(t / duracion * 6) % 2 == 0 ? Color.Lerp(Color.white, estado.Color, 0.6f) : Color.white;
                yield return null;
            }
            sprite.color = Color.white;
        }

        /// <summary>
        /// Se cura: cruces verdes, el número sube en Menta y la barra se llena de a poco.
        /// </summary>
        public IEnumerator Curar(int cantidad, int desde, int hasta, int maxima)
        {
            animacion.Reproducir("idle");
            SonidoRift.Efecto("curar");
            if (efectoCurar != null && efectoCurar.Length > 0) StartCoroutine(CuadrosSobreSprite(efectoCurar, 16f));
            if (numeroFlotante != null) StartCoroutine(Subir("+" + cantidad.ToString("N0", Colombia), PaletaUI.Menta));
            const float duracion = 0.8f;
            for (float t = 0; t < duracion; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / duracion);
                MostrarVida(Mathf.RoundToInt(Mathf.Lerp(desde, hasta, k)), maxima);
                sprite.color = Color.Lerp(Color.white, new Color(0.6f, 1f, 0.75f), Mathf.PingPong(t * 6, 1));
                yield return null;
            }
            sprite.color = Color.white;
            MostrarVida(hasta, maxima);
        }

        /// <summary>Un texto que sube derecho desde el enemigo y se apaga (para curas).</summary>
        IEnumerator Subir(string texto, Color color, float alto = 0.6f)
        {
            var capa = Capa(out _);
            var sombra = Nuevo(texto, PaletaUI.Tinta, capa);
            var numero = Nuevo(texto, color, capa);
            var desde = PuntoDelSprite(new Vector2(0, alto));
            const float duracion = 1.1f;
            for (float t = 0; t < duracion; t += Time.deltaTime)
            {
                float k = t / duracion;
                Poner(numero, sombra, k < 0.15f ? 32 : 24, desde + new Vector2(0, Mathf.Round(30 * Mathf.Sqrt(k))), 0);
                numero.alpha = sombra.alpha = k < 0.7f ? 1 : 1f - Mathf.Floor((k - 0.7f) / 0.3f * 4) / 4f;
                yield return null;
            }
            Destroy(numero.gameObject);
            Destroy(sombra.gameObject);
        }

        /// <summary>Cuadros al doble, centrados en el cuerpo del enemigo (los pies abajo).</summary>
        IEnumerator CuadrosSobreSprite(Sprite[] cuadros, float fps) => CuadrosSobreSprite(cuadros, fps, Color.white);

        IEnumerator CuadrosSobreSprite(Sprite[] cuadros, float fps, Color color)
        {
            var capa = Capa(out var fondo);
            var img = NuevaImagen(capa, fondo, cuadros[0], PuntoDelSprite(new Vector2(0, -0.2f)));
            img.rectTransform.sizeDelta = cuadros[0].rect.size * 2;
            img.color = color;
            foreach (var c in cuadros)
            {
                img.sprite = c;
                yield return new WaitForSeconds(1f / fps);
            }
            Destroy(img.gameObject);
        }

        public enum Efecto { Ninguno, Bala, Explosion, ExplosionGrande, Fuego, Hielo, Rayo }

        /// <summary>Sprites de los efectos de golpe (chispa, explosión y la cruz de acierto).</summary>
        public CartasEspeciales Efectos { get; set; }
        public Sprite[] EfectoCosmetico { get; set; }

        /// <summary>El enemigo recibe una jugada de un solo golpe.</summary>
        public void RecibirGolpe(int dano, Color color, bool bloqueado)
        {
            RecibirGolpe(dano, color, bloqueado, Efecto.Ninguno);
        }

        /// <summary>Reproduce el golpe con el efecto visual correspondiente al ataque.</summary>
        public void RecibirGolpe(int dano, Color color, bool bloqueado, Efecto efecto)
        {
            if (bloqueado)
            {
                animacion.Reproducir("bloqueo");
                if (numeroFlotante != null) StartCoroutine(Flotar("Bloqueado", PaletaUI.Suave, 0, NumeroCentro(), DireccionAlAzar()));
                return;
            }
            Impacto(dano, color, null, efecto);
        }

        /// <summary>
        /// Espera a que termine el golpe que ya fue iniciado por <see cref="RecibirGolpe"/>.
        /// </summary>
        public IEnumerator EsperarFinGolpe(int dano, bool bloqueado, Efecto efecto)
        {
            float duracion = DuracionGolpe(dano, bloqueado);
            if (!bloqueado && efecto != Efecto.Ninguno)
                duracion += 1f;
            yield return new WaitForSecondsRealtime(duracion);
        }

        float DuracionGolpe(int dano, bool bloqueado)
        {
            float duracionAnimacion = animacion != null ? animacion.Duracion("golpe") : 0f;
            if (bloqueado)
                return Mathf.Max(duracionAnimacion, 0.5f);

            float pausa = dano >= GolpeMedio ? 0.4f : 0.25f;
            const float entrada = 0.24f;
            const float destello = 0.06f;
            const float salida = 0.3f;
            const float margen = 0.1f;
            return Mathf.Max(duracionAnimacion, entrada + destello + pausa + salida + margen);
        }

        /// <summary>
        /// Un golpe, solo o de una ráfaga: se sacude, parpadea y sale el número. <paramref name="donde"/>
        /// es un punto del sprite entre (-1,-1) y (1,1); null = debajo del enemigo. El número
        /// sale en diagonal hacia afuera de ese lado.
        /// </summary>
        public void Impacto(int dano, Color color, Vector2? donde, Efecto efecto)
        {
            animacion.Reproducir("golpe");
            SonidoRift.Efecto(efecto switch
            {
                Efecto.Bala => "bala", Efecto.Explosion => "explosion", Efecto.ExplosionGrande => "boom",
                Efecto.Fuego => "fuego", Efecto.Hielo => "hielo", Efecto.Rayo => "rayo", _ => "golpe",
            }, 0.12f);
            StopCoroutine(nameof(Sacudir));
            StartCoroutine(nameof(Sacudir));
            var punto = donde.HasValue ? PuntoDelSprite(donde.Value) : NumeroCentro();
            var direccion = donde.HasValue && Mathf.Abs(donde.Value.x) > 0.1f ? new Vector2(Mathf.Sign(donde.Value.x), 0) : DireccionAlAzar();
            if (efecto != Efecto.Ninguno && Efectos != null) StartCoroutine(MostrarEfecto(punto, efecto));
            if (numeroFlotante != null) StartCoroutine(Flotar("-" + dano.ToString("N0", Colombia), color, dano, punto, direccion));
        }

        /// <summary>Un punto del cuerpo del enemigo, en coordenadas de la capa de números.</summary>
        Vector2 PuntoDelSprite(Vector2 relativo)
        {
            var capa = Capa(out _);
            // el centro del rectángulo, no el pivote (que va a los pies)
            var rt = sprite.rectTransform;
            var centro = (Vector2)capa.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
            var mitad = sprite.rectTransform.rect.size / 2;
            return centro + Vector2.Scale(relativo, mitad);
        }

        Vector2 NumeroCentro() => Capa(out _).InverseTransformPoint(numeroFlotante.rectTransform.position);

        static Vector2 DireccionAlAzar() => new Vector2(Random.value < 0.5f ? -1 : 1, 0);

        /// <summary>Los números y efectos van en el Canvas, encima de la escena: así no se sacuden con ella.</summary>
        Transform Capa(out RectTransform fondo)
        {
            var areaSegura = GetComponentInParent<AreaSegura>();
            fondo = areaSegura != null ? (RectTransform)areaSegura.transform : (RectTransform)transform;
            return fondo.parent != null ? fondo.parent : fondo;
        }

        /// <summary>Un texto que sale flotando del enemigo ("¡ABSORBE!", "¡FALLA!").</summary>
        public void Texto(string texto, Color color)
        {
            if (numeroFlotante != null) StartCoroutine(Flotar(texto, color, 0, NumeroCentro(), DireccionAlAzar()));
        }

        /// <summary>Deja el sprite visible y en su lugar (al cambiar de jugador, después de Morir).</summary>
        public void Reaparecer()
        {
            sprite.color = Color.white;
            sprite.rectTransform.anchoredPosition = posicionSprite;
            animacion.Reproducir("idle");
        }

        /// <summary>Lo deja apagado (el bicho de este jugador ya murió).</summary>
        public void Apagar() => sprite.color = new Color(1, 1, 1, 0.25f);

        /// <summary>Turno del enemigo: reproduce la animación de la acción.</summary>
        public void Actuar(string accion) => animacion.Reproducir(accion);

        public IEnumerator Morir()
        {
            animacion.Reproducir("muerte");
            SonidoRift.Efecto("muerte", 0.05f);
            yield return new WaitForSeconds(animacion.Duracion("muerte") + 0.3f);
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                sprite.color = new Color(1, 1, 1, 1f - t / 0.3f);
                yield return null;
            }
            sprite.color = new Color(1, 1, 1, 0);
        }

        /// <summary>El enemigo nuevo cae un poco desde arriba mientras aparece.</summary>
        public IEnumerator Entrar()
        {
            const float duracion = 0.35f;
            for (float t = 0; t < duracion; t += Time.deltaTime)
            {
                float k = t / duracion;
                sprite.color = new Color(1, 1, 1, k);
                sprite.rectTransform.anchoredPosition = posicionSprite + new Vector2(0, Mathf.Round(16 * (1 - k) * (1 - k)));
                yield return null;
            }
            sprite.color = Color.white;
            sprite.rectTransform.anchoredPosition = posicionSprite;
        }

        IEnumerator Sacudir()
        {
            var rt = sprite.rectTransform;
            int[] pasos = { 4, -4, 3, -3, 2, -1, 0 };
            foreach (int dx in pasos)
            {
                rt.anchoredPosition = posicionSprite + new Vector2(dx, 0);
                sprite.color = dx != 0 && dx % 2 == 0 ? ColorGolpe : Color.white;
                yield return new WaitForSeconds(0.04f);
            }
            rt.anchoredPosition = posicionSprite;
            sprite.color = Color.white;
        }

        /// <summary>
        /// El número sale chico del enemigo y viene hacia el jugador en diagonal, creciendo y
        /// girando un poco. Choca con la pantalla: se pasa de tamaño, destella en blanco y
        /// sacude todo lo de atrás. Después resbala y se apaga. Crece de a 8 px para que la
        /// fuente siga nítida.
        /// </summary>
        IEnumerator Flotar(string texto, Color color, int dano, Vector2 desde, Vector2 direccion)
        {
            // según el golpe: tamaño final (múltiplo de 8) y fuerza de la sacudida en px
            int final = dano >= GolpeFuerte ? 32 : dano >= GolpeMedio ? 24 : 16;
            int fuerza = dano >= GolpeFuerte ? 3 : dano >= GolpeMedio ? 2 : dano > 0 ? 1 : 0;
            bool chico = final == 16;

            var capa = Capa(out var fondo);
            var sombra = Nuevo(texto, PaletaUI.Tinta, capa);
            var numero = Nuevo(texto, color, capa);
            // hacia afuera y hacia abajo (hacia el jugador), con un poco de azar
            var hasta = desde + new Vector2(direccion.x * Random.Range(14f, 26f), -Random.Range(14f, 24f));
            float giro = -direccion.x * Random.Range(6f, 12f);

            // 1. viene hacia la pantalla, acelerando y girando
            const float llegada = 0.24f;
            for (float t = 0; t < llegada; t += Time.deltaTime)
            {
                float k = t / llegada;
                k *= k;
                int tam = Mathf.Max(8, Mathf.RoundToInt(Mathf.Lerp(8, final, k) / 8) * 8);
                Poner(numero, sombra, tam, Vector2.Lerp(desde, hasta, k), giro * k);
                yield return null;
            }

            // 2. choca: se pasa de tamaño y de giro, destella y sacude la escena
            Poner(numero, sombra, final + 8, hasta, giro * 1.4f);
            numero.color = Color.white;
            if (fuerza > 0) StartCoroutine(SacudirPantalla(fondo, fuerza));
            yield return new WaitForSeconds(0.06f);
            numero.color = color;
            Poner(numero, sombra, final, hasta, giro);
            yield return new WaitForSeconds(chico ? 0.25f : 0.4f);

            // 3. resbala por el vidrio, sigue girando y se apaga en 4 pasos
            const float salida = 0.3f;
            for (float t = 0; t < salida; t += Time.deltaTime)
            {
                float k = t / salida;
                Poner(numero, sombra, final, hasta + new Vector2(direccion.x * 4 * k, -Mathf.Round(14 * k * k)), giro * (1 + 0.5f * k));
                float alfa = 1f - Mathf.Floor(k * 4) / 4f;
                numero.alpha = sombra.alpha = alfa;
                yield return null;
            }
            Destroy(numero.gameObject);
            Destroy(sombra.gameObject);
        }

        /// <summary>
        /// La chispa, la explosión o el golpe del elemento. Las armas además llevan la cruz
        /// de acierto (como en los FPS); los hechizos no.
        /// </summary>
        IEnumerator MostrarEfecto(Vector2 punto, Efecto efecto)
        {
            var capa = Capa(out var fondo);
            bool usarCosmetico = EfectoCosmetico != null && EfectoCosmetico.Length > 0;
            var cuadros = usarCosmetico ? EfectoCosmetico : efecto switch
            {
                Efecto.Bala => Efectos.impacto,
                Efecto.Fuego => Efectos.fuego,
                Efecto.Hielo => Efectos.hielo,
                Efecto.Rayo => Efectos.rayo,
                _ => Efectos.explosion,
            };
            int escala = usarCosmetico ? 2 : efecto == Efecto.ExplosionGrande ? 2 : 1;
            float fps = usarCosmetico ? 12f : 24f;
            if (cuadros != null && cuadros.Length > 0)
                StartCoroutine(Cuadros(capa, fondo, cuadros, punto, escala, fps));
            bool arma = efecto == Efecto.Bala || efecto == Efecto.Explosion || efecto == Efecto.ExplosionGrande;
            if (!arma || Efectos.hitmarker == null) yield break;

            var marca = NuevaImagen(capa, fondo, Efectos.hitmarker, punto);
            marca.transform.SetAsLastSibling();
            yield return Hitmarker.Animar(marca);
        }

        IEnumerator Cuadros(
            Transform capa,
            RectTransform fondo,
            Sprite[] cuadros,
            Vector2 punto,
            int escala,
            float fps)
        {
            var img = NuevaImagen(capa, fondo, cuadros[0], punto);
            img.rectTransform.sizeDelta = cuadros[0].rect.size * escala;
            foreach (var c in cuadros)
            {
                img.sprite = c;
                yield return new WaitForSeconds(1f / fps);
            }
            Destroy(img.gameObject);
        }

        static UnityEngine.UI.Image NuevaImagen(Transform capa, RectTransform fondo, Sprite sprite, Vector2 punto)
        {
            var go = new GameObject("Efecto", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image)) { layer = fondo.gameObject.layer };
            go.transform.SetParent(capa, false);
            // encima de todo, también de la lluvia del Arsenal y su hongo
            go.transform.SetAsLastSibling();
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = sprite.rect.size;
            img.rectTransform.localPosition = new Vector2(Mathf.Round(punto.x), Mathf.Round(punto.y));
            return img;
        }

        TMP_Text Nuevo(string texto, Color color, Transform capa)
        {
            var t = Instantiate(numeroFlotante, capa);
            t.transform.SetAsLastSibling();
            t.gameObject.SetActive(true);
            t.text = texto;
            t.color = color;
            t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.rectTransform.sizeDelta = new Vector2(400, 64);
            return t;
        }

        /// <summary>La sombra en Tinta va corrida hacia abajo: más tamaño, más relieve.</summary>
        static void Poner(TMP_Text numero, TMP_Text sombra, int tam, Vector2 pos, float giro)
        {
            numero.rectTransform.localRotation = sombra.rectTransform.localRotation = Quaternion.Euler(0, 0, giro);
            pos = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y));
            int corrimiento = tam / 8;
            numero.fontSize = sombra.fontSize = tam;
            numero.rectTransform.localPosition = pos;
            sombra.rectTransform.localPosition = pos + new Vector2(corrimiento, -corrimiento);
        }

        bool sacudiendo;

        IEnumerator SacudirPantalla(RectTransform pantalla, int fuerza)
        {
            // si ya se está sacudiendo, el origen guardado sería uno corrido
            if (sacudiendo) yield break;
            sacudiendo = true;
            var origen = pantalla.anchoredPosition;
            for (int f = fuerza; f > 0; f--)
            {
                pantalla.anchoredPosition = origen + new Vector2(Random.Range(0, 2) * 2 - 1, Random.Range(0, 2) * 2 - 1) * f;
                yield return new WaitForSeconds(0.035f);
                pantalla.anchoredPosition = origen + new Vector2(Random.Range(-1, 2), Random.Range(-1, 2)) * (f / 2);
                yield return new WaitForSeconds(0.035f);
            }
            pantalla.anchoredPosition = origen;
            sacudiendo = false;
        }
    }
}
