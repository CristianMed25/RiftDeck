using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RiftDeck.UI
{
    /// <summary>
    /// Sonido del juego. Los efectos salen de Resources/Sonido/Efectos (id.wav o id_1.wav, id_2.wav…
    /// como variantes) y cada vez suenan con un tono un poco distinto, para que no se repitan iguales.
    /// La música sale de Resources/Sonido/Musica: "menu" en todas las escenas y "combate" en Combate,
    /// con un fundido al cambiar. Los volúmenes son los de Configuración (Ajustes.Musica y Efectos).
    /// Todo el audio lo genera tools/sonidos.py (es nuestro, sin licencias de terceros).
    /// </summary>
    public class SonidoRift : MonoBehaviour
    {
        const int Canales = 10;
        const float Fundido = 0.8f;

        static SonidoRift instancia;
        readonly Dictionary<string, List<AudioClip>> efectos = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, AudioClip> musicas = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> ultimaVez = new Dictionary<string, float>();
        AudioSource[] canales;
        AudioSource musica;
        int siguiente;
        string musicaActual;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Crear()
        {
            if (instancia != null) return;
            var go = new GameObject("SonidoRift");
            DontDestroyOnLoad(go);
            instancia = go.AddComponent<SonidoRift>();
            instancia.Cargar();
            SceneManager.sceneLoaded += (s, m) => instancia.MusicaDeEscena(s.name);
            instancia.MusicaDeEscena(SceneManager.GetActiveScene().name);
        }

        void Cargar()
        {
            foreach (var c in Resources.LoadAll<AudioClip>("Sonido/Efectos"))
            {
                string id = c.name;
                int guion = id.LastIndexOf('_');
                if (guion > 0 && int.TryParse(id.Substring(guion + 1), out _)) id = id.Substring(0, guion);
                if (!efectos.TryGetValue(id, out var l)) efectos[id] = l = new List<AudioClip>();
                l.Add(c);
            }
            foreach (var c in Resources.LoadAll<AudioClip>("Sonido/Musica")) musicas[c.name] = c;
            canales = new AudioSource[Canales];
            for (int i = 0; i < Canales; i++)
            {
                canales[i] = gameObject.AddComponent<AudioSource>();
                canales[i].playOnAwake = false;
            }
            musica = gameObject.AddComponent<AudioSource>();
            musica.loop = true;
            musica.playOnAwake = false;
        }

        readonly List<RaycastResult> tocados = new List<RaycastResult>();

        /// <summary>Clic en cualquier botón, pestaña, interruptor o slider de la UI: "boton".</summary>
        void Update()
        {
            if (!PresionoEsteCuadro(out var pos) || EventSystem.current == null) return;
            var datos = new PointerEventData(EventSystem.current) { position = pos };
            tocados.Clear();
            EventSystem.current.RaycastAll(datos, tocados);
            if (tocados.Count == 0) return;
            var sel = tocados[0].gameObject.GetComponentInParent<Selectable>();
            if (sel != null && sel.IsInteractable()) Efecto("boton", 0.1f, 0.8f);
        }

        static bool PresionoEsteCuadro(out Vector2 pos)
        {
#if ENABLE_INPUT_SYSTEM
            var p = UnityEngine.InputSystem.Pointer.current;
            pos = p != null ? p.position.ReadValue() : Vector2.zero;
            return p != null && p.press.wasPressedThisFrame;
#else
            pos = Input.mousePosition;
            return Input.GetMouseButtonDown(0);
#endif
        }

        void MusicaDeEscena(string escena) => Musica(escena == "Combate" ? "combate" : "menu");

        /// <summary>Un efecto con tono al azar (±variacion). Si sonó hace menos de 30 ms, no se repite.</summary>
        public static void Efecto(string id, float variacion = 0.08f, float volumen = 1f)
        {
            if (instancia == null || string.IsNullOrEmpty(id)) return;
            if (!instancia.efectos.TryGetValue(id, out var l) || l.Count == 0) return;
            float ahora = Time.unscaledTime;
            if (instancia.ultimaVez.TryGetValue(id, out var antes) && ahora - antes < 0.03f) return;
            instancia.ultimaVez[id] = ahora;
            var canal = instancia.canales[instancia.siguiente];
            instancia.siguiente = (instancia.siguiente + 1) % Canales;
            canal.clip = l[Random.Range(0, l.Count)];
            canal.pitch = 1f + Random.Range(-variacion, variacion);
            canal.volume = Ajustes.Efectos * volumen;
            canal.Play();
        }

        public static void Musica(string id)
        {
            if (instancia == null || id == instancia.musicaActual) return;
            if (!instancia.musicas.TryGetValue(id, out var clip)) return;
            instancia.musicaActual = id;
            instancia.StopAllCoroutines();
            instancia.StartCoroutine(instancia.Cambiar(clip));
        }

        public static void ActualizarVolumen()
        {
            if (instancia != null && instancia.musica != null) instancia.musica.volume = VolumenMusica;
        }

        static float VolumenMusica => Ajustes.Musica * 0.45f;

        IEnumerator Cambiar(AudioClip clip)
        {
            float desde = musica.volume;
            if (musica.isPlaying)
                for (float t = 0; t < Fundido; t += Time.unscaledDeltaTime) { musica.volume = Mathf.Lerp(desde, 0, t / Fundido); yield return null; }
            musica.clip = clip;
            musica.Play();
            for (float t = 0; t < Fundido; t += Time.unscaledDeltaTime) { musica.volume = Mathf.Lerp(0, VolumenMusica, t / Fundido); yield return null; }
            musica.volume = VolumenMusica;
        }
    }
}
