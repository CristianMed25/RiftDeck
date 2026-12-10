using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using RiftDeck.Combate;

namespace RiftDeck.UI
{
    /// <summary>
    /// Carta: costo arriba a la izquierda, daño arriba a la derecha, ícono del tipo al
    /// centro y franja de color abajo. La raíz es un hueco fijo para el Layout Group; lo
    /// que se mueve (inspeccionar, arrastrar, volar a la zona de jugada) es el hijo
    /// "Visual", que lleva su propio Canvas para dibujarse encima de las demás.
    /// Los toques se los pasa a <see cref="ManoCartas"/>, que decide qué hacer.
    /// </summary>
    public class CardView : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerClickHandler
    {
        const int EscalaIcono = 2;
        const float Suavizado = 22f;
        const float EscalaInspeccion = 4f / 3f;
        const float SubidaInspeccion = 30f;
        const int OrdenInspeccion = 5;
        const int OrdenArrastre = 10;
        const int OrdenPresentar = 12;
        const float EscalaReparto = 0.5f;
        const float DuracionVuelta = 0.25f;
        const float EscalaPresentar = 2f;

        [SerializeField] RectTransform visual;
        [SerializeField] UnityEngine.UI.Image franja;
        [SerializeField] UnityEngine.UI.Image icono;
        [SerializeField] UnityEngine.UI.Image brillo;
        [SerializeField] TMP_Text costo;
        [SerializeField] TMP_Text dano;
        [SerializeField] CanvasGroup grupo;
        [SerializeField] Canvas capa;
        [Tooltip("Arte a tamaño real que tapa la cara (cartas de tarot)")]
        [SerializeField] UnityEngine.UI.Image arte;
        [Tooltip("Marco de las cartas especiales, debajo del arte (puede llevar el material prismático)")]
        [SerializeField] UnityEngine.UI.Image marco;
        [Tooltip("Reverso que tapa la carta mientras se reparte (el dorso equipado en la Tienda)")]
        [SerializeField] UnityEngine.UI.Image dorso;
        [Header("Costo")]
        [SerializeField] NumeroPixel cifrasCosto;
        [Tooltip("Cifras de 9 px para la gema de las cartas normales")]
        [SerializeField] Sprite[] cifrasGrandes;
        [Tooltip("Cifras de 5x7 para el anillo de costo de las cartas de Spire of Ash")]
        [SerializeField] Sprite[] cifrasChicas;

        public DatosCarta Datos { get; private set; }
        public CartaSO Carta { get; private set; }
        public ManoCartas Mano { get; set; }
        public RectTransform Visual => visual;
        public RectTransform Raiz => (RectTransform)transform;
        public int IndiceMano { get; set; }

        // ---------- En línea: id estable y carta tapada ----------

        static int siguienteId;

        /// <summary>
        /// Id de la carta en la partida, igual en los dos teléfonos: se da al entrar a una mano
        /// (los dos simulan lo mismo en el mismo orden). 0 = todavía no está en ninguna mano.
        /// </summary>
        public int IdRed { get; private set; }

        public static void ReiniciarIds() => siguienteId = 0;

        public void AsignarId() { if (IdRed == 0) IdRed = ++siguienteId; }

        /// <summary>En línea, la mano del rival se ve boca abajo (con el dorso equipado).</summary>
        public bool Tapada { get; private set; }

        public void Tapar(bool tapar, Sprite reverso)
        {
            // sin cambio no se toca el dorso (lo usa la vuelta del reparto)
            if (Tapada == tapar) return;
            Tapada = tapar;
            if (dorso == null) return;
            if (tapar && reverso != null && dorso.sprite != reverso)
            {
                dorso.sprite = reverso;
                dorso.rectTransform.sizeDelta = reverso.rect.size;
            }
            if (tapar) dorso.transform.SetAsLastSibling();
            dorso.gameObject.SetActive(tapar && dorso.sprite != null);
        }

        readonly List<DatosEstado> estados = new List<DatosEstado>();
        public IReadOnlyList<DatosEstado> Estados => estados;

        public int Costo
        {
            get
            {
                int c = Datos.costo;
                foreach (var e in estados) c += e.costoExtra;
                return Mathf.Max(0, c);
            }
        }

        Vector2 desplazamiento, desplazamientoObjetivo, agarre;
        float escala = 1f, escalaObjetivo = 1f;
        float vuelta = 1f;
        bool inspeccionada, arrastrando, presentando;
        bool cartaGenerada;
        Vector2 posicionCosto;
        Color colorGema;
        bool costoEnAnillo;

        void Awake()
        {
            foreach (var grafico in GetComponentsInChildren<Graphic>(true))
                grafico.raycastTarget = false;

            if (costo == null || dano == null || visual == null || franja == null || icono == null ||
                brillo == null || grupo == null || capa == null)
            {
                Debug.LogError("CardView: el prefab no tiene todos sus referencias visuales asignadas.", this);
                return;
            }
            var rt = (RectTransform)costo.transform.parent;
            if (rt == null)
            {
                Debug.LogError("CardView: el contador de costo debe tener un padre RectTransform.", this);
                return;
            }
            posicionCosto = rt.anchoredPosition;
            if (rt.TryGetComponent<UnityEngine.UI.Image>(out var gema)) colorGema = gema.color;

            if (!TryGetComponent<Graphic>(out var graficoRaiz))
            {
                var caja = gameObject.AddComponent<UnityEngine.UI.Image>();
                caja.color = new Color(1f, 1f, 1f, 0f);
                graficoRaiz = caja;
            }

            graficoRaiz.raycastTarget = true;
            hitbox = graficoRaiz;
        }

        Graphic hitbox;

        public void Bind(DatosCarta datos, TiposDano tipos, Sprite arteCompleto = null, Sprite marcoEspecial = null,
            Material materialMarco = null, bool conCosto = false, bool conDano = false)
        {
            Datos = datos;
            LiberarCartaGenerada();
            Carta = CrearCartaDeUI(datos);
            cartaGenerada = true;
            Sprite ilustracion = arteCompleto != null ? arteCompleto : datos.spriteIlustracion;
            MostrarArte(ilustracion, conCosto, conDano);
            MostrarMarco(arteCompleto != null ? marcoEspecial : null, materialMarco);
            estados.Clear();
            costo.text = datos.costo.ToString();
            dano.text = datos.dano.ToString();
            ColocarCosto(datos.Es(DatosCarta.Hechizo));
            MostrarCosto();

            var tipo = tipos != null ? tipos.Buscar(datos.tipo) : null;
            franja.color = tipo != null ? tipo.color : Color.gray;
            icono.enabled = tipo != null && tipo.icono != null;
            if (icono.enabled)
            {
                icono.sprite = tipo.icono;
                icono.rectTransform.sizeDelta = tipo.icono.rect.size * EscalaIcono;
            }
            if (dorso != null) dorso.gameObject.SetActive(Tapada);
            SetEnZona(false);
            SetJugable(true);
        }

        public void BindCarta(CartaSO carta, TiposDano tipos)
        {
            if (carta == null) throw new System.ArgumentNullException(nameof(carta));
            Bind(new DatosCarta(carta.nombreCarta, carta.costo, carta.valorBase, carta.tipoDano.ToString()),
                tipos, carta.spriteIlustracion, null, null, true, false);
            LiberarCartaGenerada();
            Carta = carta;
            MostrarVelocidad(carta.velocidad);
            // sabotajes y respuestas no hacen daño: sin número arriba
            if (!carta.EsAtaque)
            {
                dano.text = "";
                franja.color = carta.categoria == CategoriaCarta.Sabotaje ? PaletaUI.Rosa
                    : carta.categoria == CategoriaCarta.Utilidad ? PaletaUI.Oro : PaletaUI.Menta;
                if (carta.iconoCentro != null)
                {
                    icono.enabled = true;
                    icono.sprite = carta.iconoCentro;
                    icono.rectTransform.sizeDelta = carta.iconoCentro.rect.size * EscalaIcono;
                }
            }
        }

        TMP_Text textoVelocidad;

        /// <summary>Etiqueta en la franja: RAFAGA o RAPIDA (las Lentas no llevan).</summary>
        void MostrarVelocidad(Velocidad v)
        {
            if (v == Velocidad.Lenta) { if (textoVelocidad != null) textoVelocidad.text = ""; return; }
            if (textoVelocidad == null)
            {
                var go = Instantiate(dano.gameObject, franja.transform);
                go.name = "Velocidad";
                textoVelocidad = go.GetComponent<TMP_Text>();
                var r = (RectTransform)go.transform;
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f);
                // justo encima de la franja, para no taparla
                r.offsetMin = new Vector2(0, 10); r.offsetMax = new Vector2(0, 10);
                textoVelocidad.alignment = TextAlignmentOptions.Center;
                textoVelocidad.textWrappingMode = TextWrappingModes.NoWrap;
                textoVelocidad.raycastTarget = false;
                textoVelocidad.fontSize = 8;
                textoVelocidad.characterSpacing = 0;
            }
            textoVelocidad.color = PaletaUI.Tinta;
            textoVelocidad.text = v == Velocidad.Rafaga ? "RAFAGA" : "RAPIDA";
        }

        void OnDestroy() => LiberarCartaGenerada();

        void LiberarCartaGenerada()
        {
            if (cartaGenerada && Carta != null)
                Destroy(Carta);
            cartaGenerada = false;
        }

        CartaSO CrearCartaDeUI(DatosCarta datos)
        {
            var carta = ScriptableObject.CreateInstance<CartaSO>();
            carta.id = datos.nombre;
            carta.nombreCarta = datos.nombre;
            carta.costo = datos.costo;
            carta.valorBase = datos.dano;
            carta.tipoDano = ConvertirTipoDano(datos.tipo);
            carta.spriteIlustracion = datos.spriteIlustracion;
            return carta;
        }

        static TipoDano ConvertirTipoDano(string tipo)
        {
            return System.Enum.TryParse(tipo, true, out TipoDano resultado)
                ? resultado
                : TipoDano.Fuego;
        }

        void MostrarArte(Sprite sprite, bool conCosto, bool conDano)
        {
            bool hay = sprite != null && arte != null;
            foreach (Transform hijo in visual)
            {
                if (hijo == brillo.transform || (arte != null && hijo == arte.transform) || (marco != null && hijo == marco.transform))
                    continue;
                bool numero = (conCosto && costo.transform.IsChildOf(hijo)) || (conDano && dano.transform.IsChildOf(hijo));
                hijo.gameObject.SetActive(!hay || numero);
            }
            if (visual.TryGetComponent<UnityEngine.UI.Image>(out var cara)) cara.enabled = !hay;
            if (arte == null) return;
            arte.transform.SetSiblingIndex(0);
            if (marco != null) marco.transform.SetSiblingIndex(0);
            arte.gameObject.SetActive(hay);
            if (hay)
            {
                arte.sprite = sprite;
                arte.rectTransform.sizeDelta = sprite.rect.size;
            }
        }

        void ColocarCosto(bool enAnillo)
        {
            costoEnAnillo = enAnillo;
            var rt = (RectTransform)costo.transform.parent;
            if (rt.TryGetComponent<UnityEngine.UI.Image>(out var gema)) gema.enabled = !enAnillo;
            rt.anchoredPosition = enAnillo ? new Vector2(-1, 0) : posicionCosto;
            costo.gameObject.SetActive(!UsaCifrasPixel());
            if (enAnillo) rt.gameObject.SetActive(true);
        }

        void MostrarCosto()
        {
            int actual = Costo;
            var color = actual > Datos.costo ? PaletaUI.Rojo : actual < Datos.costo ? PaletaUI.Menta : Color.white;
            if (UsaCifrasPixel())
                cifrasCosto.Mostrar(actual, color, costoEnAnillo ? cifrasChicas : cifrasGrandes);
            if (costo.transform.parent.TryGetComponent<UnityEngine.UI.Image>(out var gema))
                gema.color = actual != Datos.costo ? PaletaUI.Noche : colorGema;
            costo.text = actual.ToString();
            costo.color = color;
        }

        bool UsaCifrasPixel()
        {
            Sprite[] cifras = costoEnAnillo ? cifrasChicas : cifrasGrandes;
            return cifrasCosto != null && cifras != null && cifras.Length >= 10;
        }

        public IEnumerator RecibirEstado(DatosEstado estado, Sprite[] cuadros)
        {
            UnityEngine.UI.Image efecto = null;
            if (cuadros != null && cuadros.Length > 0)
            {
                var go = new GameObject("Efecto", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image))
                    { layer = gameObject.layer };
                efecto = go.GetComponent<UnityEngine.UI.Image>();
                efecto.rectTransform.SetParent(visual, false);
                efecto.rectTransform.anchorMin = efecto.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                efecto.rectTransform.sizeDelta = cuadros[0].rect.size;
                efecto.raycastTarget = false;
                efecto.color = estado.Color;
            }
            var cara = visual.GetComponent<UnityEngine.UI.Image>();
            int total = cuadros != null ? cuadros.Length : 6;
            for (int i = 0; i < total; i++)
            {
                if (efecto != null)
                {
                    efecto.sprite = cuadros[i];
                    efecto.transform.SetAsLastSibling();
                }
                if (cara != null && cara.enabled) cara.color = i % 4 < 2 ? Color.Lerp(Color.white, estado.Color, 0.5f) : Color.white;
                if (i == total / 2)
                {
                    estados.Add(estado);
                    MostrarCosto();
                    StartCoroutine(SaltarCosto());
                }
                yield return new WaitForSeconds(1f / 20f);
            }
            if (cara != null) cara.color = Color.white;
            if (efecto != null) Destroy(efecto.gameObject);
        }

        /// <summary>Quita todos los estados de la carta (piso nuevo: la Penitencia se va).</summary>
        public void LimpiarEstados()
        {
            if (estados.Count == 0) return;
            estados.Clear();
            MostrarCosto();
        }

        public void PonerEstado(DatosEstado estado)
        {
            if (estado == null || estados.Contains(estado)) return;
            estados.Add(estado);
            MostrarCosto();
        }

        public void QuitarEstados()
        {
            if (estados.Count == 0) return;
            estados.Clear();
            MostrarCosto();
        }

        IEnumerator SaltarCosto()
        {
            var rt = (RectTransform)costo.transform.parent;
            var base_ = rt.anchoredPosition;
            foreach (int dy in new[] { 4, 3, 1, 0 })
            {
                rt.anchoredPosition = base_ + new Vector2(0, dy);
                yield return new WaitForSeconds(0.05f);
            }
        }

        void MostrarMarco(Sprite sprite, Material material)
        {
            if (marco == null) return;
            marco.gameObject.SetActive(sprite != null);
            if (sprite == null) return;
            marco.sprite = sprite;
            marco.material = material;
            marco.rectTransform.sizeDelta = sprite.rect.size;
        }

        public void SetEnZona(bool enZona) => brillo.enabled = enZona;
        public void SetJugable(bool jugable) => grupo.alpha = jugable ? 1f : 0.55f;

        public void SetInspeccion(bool activa)
        {
            inspeccionada = activa;
            if (arrastrando || presentando) return;
            desplazamientoObjetivo = activa ? new Vector2(0, SubidaInspeccion) : Vector2.zero;
            escalaObjetivo = activa ? EscalaInspeccion : 1f;
            Capa(activa ? OrdenInspeccion : 0);
        }

        public void EmpezarArrastre(PointerEventData e)
        {
            arrastrando = true;
            presentando = false;
            escalaObjetivo = 1f;
            Capa(OrdenArrastre);
            agarre = PuntoLocal(e) - desplazamiento;
        }

        public void SeguirPuntero(PointerEventData e)
        {
            desplazamiento = desplazamientoObjetivo = PuntoLocal(e) - agarre;
        }

        public void TerminarArrastre()
        {
            arrastrando = false;
            SetInspeccion(false);
        }

        public void VolarDesde(Vector3 posicionMundo)
        {
            desplazamiento = Raiz.InverseTransformPoint(posicionMundo);
            desplazamientoObjetivo = Vector2.zero;
            Capa(OrdenArrastre);
        }

        public void Esconder()
        {
            escala = escalaObjetivo = 0;
            visual.localScale = Vector3.zero;
        }

        /// <summary>Aparece ya en su lugar, sin reparto (cartas guardadas del turno anterior).</summary>
        public void MostrarYa()
        {
            StopCoroutine(nameof(Reparto));
            escala = escalaObjetivo = 1f;
            visual.localScale = Vector3.one;
            desplazamiento = desplazamientoObjetivo = Vector2.zero;
            vuelta = 1f;
            if (dorso != null) dorso.gameObject.SetActive(Tapada);
        }

        public void Repartir(Vector3 desde, float retraso, Sprite reverso)
        {
            StopCoroutine(nameof(Reparto));
            StartCoroutine(Reparto(desde, retraso, reverso));
        }

        IEnumerator Reparto(Vector3 desde, float retraso, Sprite reverso)
        {
            escala = 0;
            escalaObjetivo = 0;
            if (retraso > 0) yield return new WaitForSeconds(retraso);
            desplazamiento = Raiz.InverseTransformPoint(desde);
            desplazamientoObjetivo = Vector2.zero;
            escala = EscalaReparto;
            escalaObjetivo = 1f;
            Capa(OrdenArrastre);
            bool conDorso = dorso != null && reverso != null;
            if (conDorso)
            {
                dorso.sprite = reverso;
                dorso.rectTransform.sizeDelta = reverso.rect.size;
                dorso.transform.SetAsLastSibling();
                dorso.gameObject.SetActive(true);
            }
            yield return new WaitForSeconds(0.12f);
            for (float t = 0; t < DuracionVuelta; t += Time.deltaTime)
            {
                float k = t / DuracionVuelta;
                vuelta = Mathf.Abs(Mathf.Cos(k * Mathf.PI));
                if (conDorso) dorso.gameObject.SetActive(k < 0.5f || Tapada);
                yield return null;
            }
            vuelta = 1f;
            if (conDorso) dorso.gameObject.SetActive(Tapada);
        }

        public void Presentar(Vector3 centro)
        {
            StopCoroutine(nameof(Presentacion));
            StartCoroutine(Presentacion(centro));
        }

        IEnumerator Presentacion(Vector3 centro)
        {
            presentando = true;
            Capa(OrdenPresentar);
            desplazamientoObjetivo = Raiz.InverseTransformPoint(centro);
            escalaObjetivo = EscalaPresentar;
            yield return new WaitForSeconds(0.32f);
            if (!presentando) yield break;
            presentando = false;
            desplazamientoObjetivo = inspeccionada ? new Vector2(0, SubidaInspeccion) : Vector2.zero;
            escalaObjetivo = inspeccionada ? EscalaInspeccion : 1f;
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-Suavizado * Time.deltaTime);
            if (!arrastrando) desplazamiento = Vector2.Lerp(desplazamiento, desplazamientoObjetivo, k);
            escala = Mathf.Lerp(escala, escalaObjetivo, k);
            if ((desplazamiento - desplazamientoObjetivo).sqrMagnitude < 0.25f) desplazamiento = desplazamientoObjetivo;
            if (Mathf.Abs(escala - escalaObjetivo) < 0.01f) escala = escalaObjetivo;

            visual.anchoredPosition = new Vector2(Mathf.Round(desplazamiento.x), Mathf.Round(desplazamiento.y));
            visual.localScale = new Vector3(escala * vuelta, escala, 1f);

            // el área de toque sigue a la carta cuando sube (raycastPadding negativo la agranda hacia arriba)
            if (hitbox != null)
            {
                float arriba = arrastrando ? 0f : Mathf.Max(0f, desplazamiento.y);
                var pad = new Vector4(0, 0, 0, -arriba);
                if (hitbox.raycastPadding != pad) hitbox.raycastPadding = pad;
            }

            if (!arrastrando && !inspeccionada && !presentando && desplazamiento == Vector2.zero && escala == 1f && capa.overrideSorting) Capa(0);
        }

        /// <summary>Descarte animado: la carta vuela hacia el mazo, se achica y se apaga; después se destruye.</summary>
        /// <summary>Sabotaje Carga secreta: al jugarla, en vez de dañar, ayuda al bicho (cura, barrera o limpia).</summary>
        [System.NonSerialized] public string cargaSecreta;

        UnityEngine.UI.Image marca;

        /// <summary>Marca roja de "elegida para quemar".</summary>
        public void Marcar(bool si)
        {
            if (marca == null)
            {
                var go = new GameObject("Marca", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                go.layer = gameObject.layer;
                var r = (RectTransform)go.transform;
                r.SetParent(visual, false);
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
                marca = go.GetComponent<UnityEngine.UI.Image>();
                marca.raycastTarget = false;
                marca.color = new Color(PaletaUI.Rojo.r, PaletaUI.Rojo.g, PaletaUI.Rojo.b, 0.45f);
            }
            marca.transform.SetAsLastSibling();
            marca.gameObject.SetActive(si);
            desplazamientoObjetivo = si ? new Vector2(0, 6) : Vector2.zero;
        }

        /// <summary>
        /// Se quema: la carta se oscurece de abajo hacia arriba con una línea de fuego que parpadea,
        /// suelta brasas y se apaga. Todo en pasos de píxel entero.
        /// </summary>
        public IEnumerator Quemar(float retraso)
        {
            if (retraso > 0) yield return new WaitForSeconds(retraso);
            arrastrando = presentando = inspeccionada = false;
            Capa(OrdenArrastre);
            if (marca != null) marca.gameObject.SetActive(false);
            var tam = visual.rect.size;
            RectTransform Capa_(string n, Color c)
            {
                var go = new GameObject(n, typeof(RectTransform), typeof(UnityEngine.UI.Image));
                go.layer = gameObject.layer;
                var r = (RectTransform)go.transform;
                r.SetParent(visual, false);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0f);
                r.anchoredPosition = new Vector2(0, -tam.y / 2);
                var img = go.GetComponent<UnityEngine.UI.Image>();
                img.color = c; img.raycastTarget = false;
                return r;
            }
            var carbon = Capa_("Carbon", new Color(PaletaUI.Tinta.r, PaletaUI.Tinta.g, PaletaUI.Tinta.b, 0.92f));
            var llama = Capa_("Llama", PaletaUI.Oro);
            var brasas = new List<RectTransform>();
            Color[] fuego = { PaletaUI.Oro, new Color32(0xF5, 0x89, 0x2E, 255), PaletaUI.Rojo };
            const float dur = 0.6f;
            float alto = 0;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                alto = Mathf.Round(tam.y * k / 2) * 2;
                carbon.sizeDelta = new Vector2(tam.x, alto);
                llama.sizeDelta = new Vector2(tam.x, 3);
                llama.anchoredPosition = new Vector2(0, -tam.y / 2 + alto);
                llama.GetComponent<UnityEngine.UI.Image>().color = fuego[Mathf.FloorToInt(t * 20) % fuego.Length];
                if (Random.value < 0.5f)
                {
                    var b = Capa_("Brasa", fuego[Random.Range(0, fuego.Length)]);
                    b.sizeDelta = new Vector2(2, 2);
                    b.anchoredPosition = new Vector2(Mathf.Round(Random.Range(-tam.x / 2, tam.x / 2)), -tam.y / 2 + alto);
                    brasas.Add(b);
                }
                foreach (var b in brasas) if (b != null) b.anchoredPosition += new Vector2(0, 1);
                desplazamiento += new Vector2(Mathf.Round(Random.Range(-1f, 1f)), 0);
                yield return null;
            }
            for (float t = 0; t < 0.25f; t += Time.deltaTime)
            {
                if (grupo != null) grupo.alpha = Mathf.Round((1 - t / 0.25f) * 4) / 4;
                foreach (var b in brasas) if (b != null) b.anchoredPosition += new Vector2(0, 2);
                yield return null;
            }
            Destroy(gameObject);
        }

        public IEnumerator Descartar(Vector3 hacia, float retraso)
        {
            if (retraso > 0) yield return new WaitForSeconds(retraso);
            arrastrando = presentando = inspeccionada = false;
            Capa(OrdenArrastre);
            var desde = desplazamiento;
            var destino = (Vector2)Raiz.InverseTransformPoint(hacia);
            float alfa0 = grupo != null ? grupo.alpha : 1f;
            const float dur = 0.28f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                desplazamiento = desplazamientoObjetivo = Vector2.Lerp(desde, destino, k * k);
                escala = escalaObjetivo = Mathf.Lerp(1f, 0.5f, k);
                if (grupo != null) grupo.alpha = Mathf.Lerp(alfa0, 0f, k);
                yield return null;
            }
            Destroy(gameObject);
        }

        void Capa(int orden)
        {
            capa.overrideSorting = orden > 0;
            capa.sortingOrder = orden;
        }

        Vector2 PuntoLocal(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Raiz, e.position, e.pressEventCamera, out var p);
            return p;
        }

        public void OnPointerEnter(PointerEventData e) => Mano?.Entrar(this, e);
        public void OnPointerExit(PointerEventData e) => Mano?.Salir(this, e);
        public void OnPointerDown(PointerEventData e) => Mano?.Presionar(this, e);
        public void OnPointerUp(PointerEventData e) => Mano?.Soltar(this, e);
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) => Mano?.Arrastrar(this, e);
        public void OnEndDrag(PointerEventData e) { }

        // Se limpia OnPointerClick para que no duplique las llamadas que ya procesa ManoCartas.Soltar
        public void OnPointerClick(PointerEventData e) { }
    }
}