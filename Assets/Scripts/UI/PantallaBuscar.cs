using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using RiftDeck.Red;

namespace RiftDeck.UI
{
    /// <summary>
    /// Escena "Buscar": matchmaking online. Un botón pide buscar partida; cuando el servicio
    /// empareja a dos teléfonos, salta al Lobby ya con la sesión compartida. "Cancelar" vuelve
    /// al menú. No conoce Firebase: habla solo con <see cref="IServicioRed"/>.
    ///
    /// Si no se asignan las referencias en el Inspector, construye su propia interfaz por
    /// código con el estilo del juego (<see cref="FabricaUI"/>). Los assets de estilo (fuentes
    /// y sprites) se autocompletan en el editor; usa el menú contextual "Aplicar estilo RiftDeck"
    /// si quedaron vacíos.
    /// </summary>
    public class PantallaBuscar : MonoBehaviour
    {
        [Header("Opcional: si se dejan vacíos, se crea la UI por código")]
        [SerializeField] Button botonBuscar;
        [SerializeField] Button botonCancelar;
        [SerializeField] TMP_Text estado;
        [SerializeField] TMP_InputField campoNombre;

        [Header("Estilo (autocompletado en el editor)")]
        [SerializeField] TMP_FontAsset fuenteTitulo;
        [SerializeField] TMP_FontAsset fuenteBoton;
        [SerializeField] TMP_FontAsset fuenteCuerpo;
        [SerializeField] Sprite spriteFondo;
        [SerializeField] Sprite spriteBoton;

        [Header("Navegación")]
        [SerializeField] string escenaLobby = "Lobby";
        [SerializeField] string escenaMenu = "Menu";

        IServicioRed red;

        void Awake()
        {
            SesionOnline.Reset();
            red = ServicioRedFirebase.Obtener();
            if (estado == null || botonBuscar == null || botonCancelar == null) ConstruirUI();
        }

        void OnEnable()
        {
            red.OnEstado += MostrarEstado;
            red.OnEmparejado += Emparejado;
            red.OnJugadorSale += RivalSale;
            red.OnDesconectado += Desconectado;

            if (botonBuscar != null) botonBuscar.onClick.AddListener(Buscar);
            if (botonCancelar != null) botonCancelar.onClick.AddListener(Cancelar);
            if (campoNombre != null) campoNombre.onEndEdit.AddListener(GuardarNombre);

            MostrarEstado("Pulsa BUSCAR PARTIDA");
        }

        void OnDisable()
        {
            red.OnEstado -= MostrarEstado;
            red.OnEmparejado -= Emparejado;
            red.OnJugadorSale -= RivalSale;
            red.OnDesconectado -= Desconectado;

            if (botonBuscar != null) botonBuscar.onClick.RemoveListener(Buscar);
            if (botonCancelar != null) botonCancelar.onClick.RemoveListener(Cancelar);
            if (campoNombre != null) campoNombre.onEndEdit.RemoveListener(GuardarNombre);
        }

        void GuardarNombre(string texto) => Ajustes.CambiarNombre(1, texto);

        void Buscar()
        {
            if (campoNombre != null) Ajustes.CambiarNombre(1, campoNombre.text);
            if (botonBuscar != null) botonBuscar.interactable = false;
            red.BuscarPartida(Ajustes.NombreCorto(1));
        }

        void Cancelar()
        {
            red.Cancelar();
            SceneManager.LoadScene(escenaMenu);
        }

        void MostrarEstado(string texto)
        {
            if (estado != null) estado.text = texto;
        }

        void Emparejado() => SceneManager.LoadScene(escenaLobby);

        void RivalSale()
        {
            MostrarEstado("El rival salió. Reintenta…");
            if (botonBuscar != null) botonBuscar.interactable = true;
        }

        void Desconectado(string motivo)
        {
            MostrarEstado("Sin conexión: " + motivo);
            if (botonBuscar != null) botonBuscar.interactable = true;
        }

        void ConstruirUI()
        {
            var lienzo = FabricaUI.Lienzo("BuscarUI");
            var raiz = lienzo.transform;

            FabricaUI.Fondo(raiz, spriteFondo, PaletaUI.CieloIndigo);

            FabricaUI.Titulo(raiz, "JUGAR ONLINE", fuenteTitulo, 24, PaletaUI.Blanco, PaletaUI.Rosa,
                new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(620f, 48f));

            FabricaUI.Texto(raiz, "TU NOMBRE", fuenteBoton, 16, PaletaUI.Suave,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 98f), new Vector2(280f, 22f), TextAlignmentOptions.Center);

            campoNombre = FabricaUI.CampoTexto(raiz, Ajustes.NombrePropio(1), "Jugador",
                spriteBoton, fuenteCuerpo, PaletaUI.Noche, PaletaUI.Blanco,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 64f), new Vector2(260f, 40f), Ajustes.LargoNombre);

            estado = FabricaUI.Texto(raiz, "Pulsa BUSCAR PARTIDA", fuenteCuerpo, 24, PaletaUI.Suave,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(560f, 40f));

            botonBuscar = FabricaUI.Boton(raiz, "BUSCAR PARTIDA", spriteBoton, fuenteBoton,
                PaletaUI.Oro, PaletaUI.Tinta, new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(230f, 46f));

            botonCancelar = FabricaUI.Boton(raiz, "CANCELAR", spriteBoton, fuenteBoton,
                PaletaUI.Violeta, PaletaUI.Blanco, new Vector2(0.5f, 0.5f), new Vector2(0f, -96f), new Vector2(170f, 30f));
        }

#if UNITY_EDITOR
        [ContextMenu("Aplicar estilo RiftDeck")]
        void AplicarEstilo()
        {
            fuenteTitulo = Cargar<TMP_FontAsset>("Assets/Fonts/PressStart2P-Regular Raster.asset");
            fuenteBoton = Cargar<TMP_FontAsset>("Assets/Fonts/Silkscreen-Bold Raster.asset");
            fuenteCuerpo = Cargar<TMP_FontAsset>("Assets/Fonts/VT323-Regular Raster.asset");
            spriteFondo = Cargar<Sprite>("Assets/Art/Fondos/fondo_menu.png");
            spriteBoton = Cargar<Sprite>("Assets/Art/UI/boton.png");
            UnityEditor.EditorUtility.SetDirty(this);
        }

        void Reset() => AplicarEstilo();

        void OnValidate()
        {
            if (fuenteTitulo && fuenteBoton && fuenteCuerpo && spriteFondo && spriteBoton) return;
            UnityEditor.EditorApplication.delayCall += () => { if (this != null) AplicarEstilo(); };
        }

        static T Cargar<T>(string ruta) where T : Object => UnityEditor.AssetDatabase.LoadAssetAtPath<T>(ruta);
#endif
    }
}
